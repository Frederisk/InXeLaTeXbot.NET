using System.Globalization;
using System.Net;

using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace InXeLaTeXbot;

/// <summary>
/// Bot entry point. The Python version registered handlers on a python-telegram-bot
/// <c>Updater</c>; following the user's choice, the C# port uses a small native dispatch
/// loop while keeping the same handler methods and call flow.
/// </summary>
public sealed class InXeLaTeXbot {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly ITelegramBotClient _bot;
    private readonly IResourceManager _resourceManager;
    private readonly IUserOptionsManager _userOptionsManager;
    private readonly IUsersManager _usersManager;
    private readonly IPreambleManager _preambleManager;
    private readonly IInlineQueryResponseDispatcher _inlineQueryResponseDispatcher;
    private readonly IMessageQueryResponseDispatcher _messageQueryResponseDispatcher;
    private readonly UserRequestQueue _inlineRequestQueue;
    private readonly UserRequestQueue _messageRequestQueue;
    private readonly List<Func<Update, CancellationToken, Task<Update?>>> _messageFilters = new();
    private readonly HashSet<Int64> _usersRequestedCustomPreambleRegistration = new();
    private readonly SemaphoreSlim _executor = new(32, 32);
    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private String? _botUsername;

    public InXeLaTeXbot(
        ITelegramBotClient bot,
        Int64 devnullChatId = -1,
        IResourceManager? resourceManager = null,
        IUserOptionsManager? userOptionsManager = null,
        IUsersManager? usersManager = null,
        IPreambleManager? preambleManager = null,
        ITeXConverter? texConverter = null,
        IInlineQueryResponseDispatcher? inlineQueryResponseDispatcher = null,
        IMessageQueryResponseDispatcher? messageQueryResponseDispatcher = null,
        IUserDataStore? userDataStore = null,
        ISettingsProvider? settingsProvider = null,
        String? botUsername = null) {
        Directory.CreateDirectory("build");

        _bot = bot;
        _botUsername = botUsername;
        _resourceManager = resourceManager ?? new ResourceManager();
        IUserDataStore resolvedUserDataStore = userDataStore ?? new UserDataStore();
        ISettingsProvider resolvedSettingsProvider = settingsProvider ?? new SettingsProvider();
        BotSettings settings = resolvedSettingsProvider.Current;
        Int32 maxConcurrency = settings.MaxConcurrentCompilations > 0
            ? settings.MaxConcurrentCompilations
            : Math.Max(1, Environment.ProcessorCount);
        SemaphoreSlim conversionSlots = new(maxConcurrency, maxConcurrency);
        _inlineRequestQueue = new UserRequestQueue(
            TimeSpan.FromMilliseconds(Math.Max(0, settings.InlineQueryDebounceMilliseconds)),
            conversionSlots,
            latestOnly: true);
        _messageRequestQueue = new UserRequestQueue(
            TimeSpan.Zero,
            conversionSlots,
            latestOnly: false);
        _userOptionsManager = userOptionsManager ?? new UserOptionsManager(resolvedUserDataStore, resolvedSettingsProvider);
        _usersManager = usersManager ?? new UsersManager(resolvedUserDataStore);
        _preambleManager = preambleManager ?? new PreambleManager(
            _resourceManager,
            resolvedUserDataStore,
            resolvedSettingsProvider);
        ITeXConverter resolvedTexConverter = texConverter ?? new TeXConverter(_preambleManager, _userOptionsManager);
        _inlineQueryResponseDispatcher = inlineQueryResponseDispatcher
                                         ?? new InlineQueryResponseDispatcher(
                                             bot,
                                             resolvedTexConverter,
                                             _resourceManager,
                                             _userOptionsManager,
                                             devnullChatId,
                                             _inlineRequestQueue);
        _messageQueryResponseDispatcher = messageQueryResponseDispatcher
                                          ?? new MessageQueryResponseDispatcher(
                                              bot,
                                              resolvedTexConverter,
                                              _resourceManager,
                                              _messageRequestQueue);

        _messageFilters.Add(FilterPreamble);
        _messageFilters.Add(FilterExpression);
    }

    internal IReadOnlyCollection<Int64> UsersRequestedCustomPreambleRegistration => _usersRequestedCustomPreambleRegistration;

    public void Launch() {
        LaunchAsync().GetAwaiter().GetResult();
    }

    public async Task LaunchAsync(CancellationToken cancellationToken = default) {
        using CancellationTokenSource linkedSource =
            CancellationTokenSource.CreateLinkedTokenSource(_cancellationTokenSource.Token, cancellationToken);
        CancellationToken token = linkedSource.Token;

        if (String.IsNullOrEmpty(_botUsername)) {
            try {
                User me = await _bot.GetMe(token);
                _botUsername = me.Username;
                logger.Debug("Bot username: " + (_botUsername ?? "<unknown>"));
            } catch (RequestException err) {
                logger.Warn("Could not resolve the bot username: " + err.Message);
            }
        }

        Int32 offset = 0;
        while (!token.IsCancellationRequested) {
            Update[]? updates;
            try {
                updates = await _bot.GetUpdates(offset: offset, timeout: 30, cancellationToken: token);
            } catch (OperationCanceledException) {
                break;
            } catch (RequestException err) {
                logger.Warn("Polling failed: " + err.Message);
                try {
                    await Task.Delay(TimeSpan.FromSeconds(1), token);
                } catch (OperationCanceledException) {
                    break;
                }

                continue;
            }

            if (updates is null) {
                continue;
            }

            foreach (Update update in updates) {
                offset = update.Id + 1;
                try {
                    await DispatchUpdate(update, token);
                } catch (Exception err) {
                    logger.Warn("Uncaught exception while handling update: " + err.Message);
                }
            }
        }
    }

    public void Stop() {
        _inlineRequestQueue.CancelAll();
        _messageRequestQueue.CancelAll();
        _cancellationTokenSource.Cancel();
    }

    public async Task DispatchUpdate(Update update, CancellationToken cancellationToken = default) {
        if (update.Type == UpdateType.Message && update.Message is { } message && message.Text is not null) {
            String? command = ExtractCommand(message.Text, _botUsername);
            if (command is null && message.Text.StartsWith('/')) {
                logger.Debug("Ignored an unknown command or a command addressed to another bot: " + message.Text);
                return;
            }

            switch (command) {
                case "start":
                    await OnStart(update, cancellationToken);
                    return;
                case "abort":
                    await OnAbort(update, cancellationToken);
                    return;
                case "help":
                    await OnHelp(update, cancellationToken);
                    return;
                case "setcustompreamble":
                    await OnSetCustomPreamble(update, cancellationToken);
                    return;
                case "getmypreamble":
                    await OnGetMyPreamble(update, cancellationToken);
                    return;
                case "getdefaultpreamble":
                    await OnGetDefaultPreamble(update, cancellationToken);
                    return;
                case "setcodeincaptionon":
                    OnSetCodeInCaptionOn(update);
                    return;
                case "setcodeincaptionoff":
                    OnSetCodeInCaptionOff(update);
                    return;
                case "setdpi":
                    await OnSetDpi(update, cancellationToken);
                    return;
                case "setengine":
                    await OnSetEngine(update, cancellationToken);
                    return;
            }

            if (command is not null) {
                logger.Debug("Ignored unknown command: " + command);
                return;
            }

            await DispatchTextMessage(update, cancellationToken);
            return;
        }

        if (update.Type == UpdateType.InlineQuery && update.InlineQuery is not null) {
            OnInlineQuery(update, cancellationToken);
        }
    }

    public async Task OnStart(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        Int64 senderId = message.From!.Id;
        if (!_usersManager.IsKnownUser(senderId)) {
            _usersManager.AddUser(senderId);
            logger.Debug("Added a new user to database");
        }

        await message.ReplyText(
            _bot,
            _resourceManager.GetString("greeting_line_one"),
            cancellationToken: cancellationToken);
        using (FileStream f = File.OpenRead("resources/demo.png")) {
            await TelegramRetry.ExecuteAsync(
                token => {
                    f.Position = 0;
                    return _bot.SendPhoto(
                        chatId: message.Chat.Id,
                        photo: new InputFileStream(f),
                        cancellationToken: token);
                },
                cancellationToken: cancellationToken);
        }

        await message.ReplyText(
            _bot,
            _resourceManager.GetString("greeting_line_two"),
            cancellationToken: cancellationToken);
    }

    public async Task OnAbort(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        Int64 senderId = message.From!.Id;
        if (_usersRequestedCustomPreambleRegistration.Remove(senderId)) {
            await message.ReplyText(
                _bot,
                _resourceManager.GetString("preamble_registration_aborted"),
                cancellationToken: cancellationToken);
        } else {
            await message.ReplyText(
                _bot,
                _resourceManager.GetString("nothing_to_abort"),
                cancellationToken: cancellationToken);
        }
    }

    public async Task OnHelp(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        String helpText = File.ReadAllText("resources/available_commands.html");
        await message.ReplyText(_bot, helpText, ParseMode.Html, cancellationToken);
    }

    public async Task OnGetMyPreamble(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        Int64 senderId = message.From!.Id;
        try {
            String preamble = _preambleManager.GetPreambleFromDatabase(senderId);
            await message.ReplyText(
                _bot,
                _resourceManager.GetString("your_preamble_custom") + preamble,
                cancellationToken: cancellationToken);
        } catch (KeyNotFoundException) {
            String preamble = _preambleManager.GetDefaultPreamble();
            await message.ReplyText(
                _bot,
                _resourceManager.GetString("your_preamble_default") + preamble,
                cancellationToken: cancellationToken);
        }
    }

    public async Task OnGetDefaultPreamble(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        String preamble = _preambleManager.GetDefaultPreamble();
        await message.ReplyText(
            _bot,
            _resourceManager.GetString("default_preamble") + preamble,
            cancellationToken: cancellationToken);
    }

    public async Task OnSetCustomPreamble(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        _usersRequestedCustomPreambleRegistration.Add(message.From!.Id);
        await message.ReplyText(
            _bot,
            _resourceManager.GetString("register_preamble"),
            cancellationToken: cancellationToken);
    }

    public async Task DispatchTextMessage(Update messageUpdate, CancellationToken cancellationToken = default) {
        foreach (Func<Update, CancellationToken, Task<Update?>> messageFilter in _messageFilters) {
            Update? filteredUpdate = await messageFilter(messageUpdate, cancellationToken);
            if (filteredUpdate is null) {
                // Update consumed
                return;
            }

            messageUpdate = filteredUpdate;
        }
    }

    public async Task<Update?> FilterPreamble(Update update, CancellationToken cancellationToken = default) {
        Int64 senderId = update.Message!.From!.Id;
        if (_usersRequestedCustomPreambleRegistration.Contains(senderId)) {
            logger.Debug("Filtered preamble text message");
            await OnPreambleArrived(update, cancellationToken);
            return null;
        }

        return update;
    }

    public async Task OnPreambleArrived(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        String preamble = message.Text!;
        Int64 senderId = message.From!.Id;
        await message.ReplyText(
            _bot,
            _resourceManager.GetString("checking_preamble"),
            cancellationToken: cancellationToken);
        TeXEngine engine = _userOptionsManager.GetEngineOption(senderId);
        (Boolean valid, String preambleErrorMessage) = _preambleManager.ValidatePreamble(
            preamble,
            engine,
            cancellationToken);
        if (valid) {
            logger.Debug($"Registering preamble for user {senderId}");
            _preambleManager.PutPreambleToDatabase(senderId, preamble);
            await message.ReplyText(
                _bot,
                _resourceManager.GetString("preamble_registered"),
                cancellationToken: cancellationToken);
            _usersRequestedCustomPreambleRegistration.Remove(senderId);
        } else {
            await message.ReplyText(_bot, preambleErrorMessage, cancellationToken: cancellationToken);
        }
    }

    public Task<Update?> FilterExpression(Update update, CancellationToken cancellationToken = default) {
        // Always consumes, last filter
        logger.Debug("Filtered expression text message");
        OnExpressionArrived(update, cancellationToken);
        return Task.FromResult<Update?>(null);
    }

    public void OnExpressionArrived(Update update, CancellationToken cancellationToken = default) {
        _messageQueryResponseDispatcher.DispatchMessageQueryResponse(update.Message!, cancellationToken);
    }

    public void OnSetCodeInCaptionOn(Update update) {
        Int64 userId = update.Message!.From!.Id;
        _userOptionsManager.SetCodeInCaptionOption(userId, true);
    }

    public void OnSetCodeInCaptionOff(Update update) {
        Int64 userId = update.Message!.From!.Id;
        _userOptionsManager.SetCodeInCaptionOption(userId, false);
    }

    public async Task OnSetDpi(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        Int64 userId = message.From!.Id;
        String text = message.Text!;
        String? valueText = ExtractCommandArgument(text);
        try {
            if (!Int64.TryParse(valueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out Int64 dpi)) {
                throw new ValueException("Incorrect dpi value");
            }

            if (dpi < 100 || dpi > 1000) {
                throw new ValueException("Incorrect dpi value");
            }

            _userOptionsManager.SetDpiOption(userId, dpi);
            await message.ReplyText(
                _bot,
                StringFormatting.Format(_resourceManager.GetString("dpi_set"), dpi),
                cancellationToken: cancellationToken);
        } catch (ValueException) {
            await message.ReplyText(
                _bot,
                _resourceManager.GetString("dpi_value_error"),
                cancellationToken: cancellationToken);
        }
    }

    public async Task OnSetEngine(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        Int64 userId = message.From!.Id;
        String? value = ExtractCommandArgument(message.Text!);

        if (value is not null && value.Equals("default", StringComparison.OrdinalIgnoreCase)) {
            _userOptionsManager.SetEngineOption(userId, null);
            TeXEngine defaultEngine = _userOptionsManager.GetEngineOption(userId);
            await message.ReplyText(
                _bot,
                StringFormatting.Format(
                    _resourceManager.GetString("engine_reset"),
                    defaultEngine.DisplayName()),
                cancellationToken: cancellationToken);
            return;
        }

        if (!TeXEngineExtensions.TryParse(value, out TeXEngine engine)) {
            await message.ReplyText(
                _bot,
                _resourceManager.GetString("engine_value_error"),
                cancellationToken: cancellationToken);
            return;
        }

        _userOptionsManager.SetEngineOption(userId, engine);
        await message.ReplyText(
            _bot,
            StringFormatting.Format(
                _resourceManager.GetString("engine_set"),
                engine.DisplayName()),
            cancellationToken: cancellationToken);
    }

    public void OnInlineQuery(Update update, CancellationToken cancellationToken = default) {
        InlineQuery inlineQuery = update.InlineQuery!;
        if (String.IsNullOrEmpty(inlineQuery.Query)) {
            return;
        }

        inlineQuery.Query = WebUtility.HtmlDecode(inlineQuery.Query).Replace("<br/>", "\n");
        _inlineQueryResponseDispatcher.DispatchInlineQueryResponse(inlineQuery, cancellationToken);
    }

    public async Task BroadcastHTMLMessage(
        String message,
        IEnumerable<Int64> userIds,
        ParseMode? parseMode = ParseMode.Html,
        Boolean force = false) {
        if (!force) {
            Console.WriteLine(message);
            Console.Write("Are you sure? yes/[no]: ");
            String? answer = Console.ReadLine();
            if (answer != "yes") {
                Console.WriteLine("Aborting!");
                return;
            }
        }

        List<Int64> users = userIds.ToList();
        List<Task<Int64>> sendTasks = users
            .Select(userId => SendMessageToUserWithLimit(userId, message, parseMode))
            .ToList();

        Int32 completed = 0;
        while (sendTasks.Count > 0) {
            Task<Int64> finishedTask = await Task.WhenAny(sendTasks);
            sendTasks.Remove(finishedTask);
            Int64 userId = await finishedTask;
            if (userId > 0) {
                logger.Debug($"Broadcast message successfully for user {userId}");
            } else {
                logger.Debug($"Failed to broadcast message for user {-userId}");
            }

            completed++;
            Console.Write($"\r{completed}/{users.Count}");
        }

        Console.WriteLine();
    }

    private async Task<Int64> SendMessageToUserWithLimit(Int64 userId, String message, ParseMode? parseMode) {
        await _executor.WaitAsync();
        try {
            return await SendMessageToUser(userId, message, parseMode);
        } finally {
            _executor.Release();
        }
    }

    private async Task<Int64> SendMessageToUser(Int64 userId, String message, ParseMode? parseMode = ParseMode.Html) {
        try {
            await TelegramRetry.ExecuteAsync(
                token => _bot.SendMessage(
                    chatId: userId,
                    text: message,
                    parseMode: parseMode ?? ParseMode.None,
                    cancellationToken: token),
                maxAttempts: 10,
                cancellationToken: _cancellationTokenSource.Token);
            return userId;
        } catch (RequestException err) {
            logger.Warn($"Could not broadcast message for {userId}, error: {err.Message}");
            return -userId;
        }
    }

    private static String? ExtractCommandArgument(String text) {
        if (!text.StartsWith('/')) {
            return null;
        }

        Int32 end = 1;
        while (end < text.Length && !Char.IsWhiteSpace(text[end])) {
            end++;
        }

        String argument = text[end..].Trim();
        return argument.Length == 0 ? null : argument;
    }

    private static String? ExtractCommand(String text, String? botUsername) {
        if (!text.StartsWith('/')) {
            return null;
        }

        Int32 end = 1;
        while (end < text.Length && !Char.IsWhiteSpace(text[end])) {
            end++;
        }

        String commandText = text[1..end];
        Int32 atIndex = commandText.IndexOf('@');
        if (atIndex >= 0) {
            String target = commandText[(atIndex + 1)..];
            commandText = commandText[..atIndex];
            if (String.IsNullOrEmpty(target)
                || !String.Equals(target, botUsername, StringComparison.OrdinalIgnoreCase)) {
                return null;
            }
        }

        return commandText.Length == 0 ? null : commandText.ToLowerInvariant();
    }
}
