using System.Net;

using InXeLaTeXbot.Configuration;
using InXeLaTeXbot.Data;
using InXeLaTeXbot.Infrastructure;
using InXeLaTeXbot.Resources;
using InXeLaTeXbot.TeX;

using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace InXeLaTeXbot.Telegram;

/// <summary>
/// Telegram bot host: owns polling, the render queues and the long-lived services.
/// Command and text handling live in <see cref="MessageCommandHandler"/>.
/// </summary>
public sealed class TeXBot {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly ITelegramBotClient _bot;
    private readonly MessageCommandHandler _commandHandler;
    private readonly BroadcastService _broadcastService;
    private readonly IInlineQueryResponseDispatcher _inlineQueryResponseDispatcher;
    private readonly UserRequestQueue _inlineRequestQueue;
    private readonly UserRequestQueue _messageRequestQueue;
    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private String? _botUsername;

    public TeXBot(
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

        IResourceManager resolvedResourceManager = resourceManager ?? new ResourceManager();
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

        IUserOptionsManager resolvedUserOptionsManager =
            userOptionsManager ?? new UserOptionsManager(resolvedUserDataStore, resolvedSettingsProvider);
        IUsersManager resolvedUsersManager = usersManager ?? new UsersManager(resolvedUserDataStore);
        IPreambleManager resolvedPreambleManager = preambleManager ?? new PreambleManager(
            resolvedResourceManager,
            resolvedUserDataStore,
            resolvedSettingsProvider);
        ITeXConverter resolvedTexConverter =
            texConverter ?? new TeXConverter(resolvedPreambleManager, resolvedUserOptionsManager);
        _inlineQueryResponseDispatcher = inlineQueryResponseDispatcher
                                         ?? new InlineQueryResponseDispatcher(
                                             bot,
                                             resolvedTexConverter,
                                             resolvedResourceManager,
                                             resolvedUserOptionsManager,
                                             devnullChatId,
                                             _inlineRequestQueue);
        IMessageQueryResponseDispatcher resolvedMessageQueryResponseDispatcher =
            messageQueryResponseDispatcher
            ?? new MessageQueryResponseDispatcher(
                bot,
                resolvedTexConverter,
                resolvedResourceManager,
                _messageRequestQueue);

        _commandHandler = new MessageCommandHandler(
            bot,
            resolvedResourceManager,
            resolvedUsersManager,
            resolvedUserOptionsManager,
            resolvedPreambleManager,
            resolvedMessageQueryResponseDispatcher,
            botUsername);
        _broadcastService = new BroadcastService(bot, _cancellationTokenSource.Token);
    }

    public void Launch() {
        this.LaunchAsync().GetAwaiter().GetResult();
    }

    public async Task LaunchAsync(CancellationToken cancellationToken = default) {
        using CancellationTokenSource linkedSource =
            CancellationTokenSource.CreateLinkedTokenSource(_cancellationTokenSource.Token, cancellationToken);
        CancellationToken token = linkedSource.Token;

        if (String.IsNullOrEmpty(_botUsername)) {
            try {
                User me = await _bot.GetMe(token);
                _botUsername = me.Username;
                _commandHandler.BotUsername = _botUsername;
                logger.Debug("Bot username: " + (_botUsername ?? "<unknown>"));
            } catch (OperationCanceledException) {
                // Shutdown while resolving the username. This is not an error: the
                // polling loop below exits immediately because the token is cancelled,
                // so cancellation is reported the same way as elsewhere in this method.
                logger.Debug("Bot username resolution was cancelled.");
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
                    await this.DispatchUpdate(update, token);
                } catch (OperationCanceledException) when (token.IsCancellationRequested) {
                    // Shutdown during an update: stop dispatching instead of logging the
                    // cancellation as an unhandled exception.
                    break;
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
        if (update.Type == UpdateType.Message && update.Message is { Text: not null }) {
            if (await _commandHandler.TryHandleCommandAsync(update, cancellationToken)) {
                return;
            }

            await _commandHandler.HandleTextMessageAsync(update, cancellationToken);
            return;
        }

        if (update.Type == UpdateType.InlineQuery && update.InlineQuery is not null) {
            this.OnInlineQuery(update, cancellationToken);
        }
    }

    public void OnInlineQuery(Update update, CancellationToken cancellationToken = default) {
        InlineQuery inlineQuery = update.InlineQuery!;
        if (String.IsNullOrEmpty(inlineQuery.Query)) {
            return;
        }

        inlineQuery.Query = WebUtility.HtmlDecode(inlineQuery.Query).Replace("<br/>", "\n");
        _inlineQueryResponseDispatcher.DispatchInlineQueryResponse(inlineQuery, cancellationToken);
    }

    public Task BroadcastHTMLMessage(
        String message,
        IEnumerable<Int64> userIds,
        ParseMode? parseMode = ParseMode.Html,
        Boolean force = false,
        CancellationToken cancellationToken = default) {
        return _broadcastService.BroadcastHtmlMessageAsync(message, userIds, parseMode, force, cancellationToken);
    }
}
