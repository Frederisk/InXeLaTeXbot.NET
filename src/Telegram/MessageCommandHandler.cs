using System.Collections.Concurrent;
using System.Globalization;

using InXeLaTeXbot.Data;
using InXeLaTeXbot.Infrastructure;
using InXeLaTeXbot.Resources;
using InXeLaTeXbot.TeX;

using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace InXeLaTeXbot.Telegram;

/// <summary>
/// Handles slash commands and plain text messages. Owns the pending custom-preamble
/// registration state.
/// </summary>
public sealed class MessageCommandHandler(
    ITelegramBotClient bot,
    IResourceManager resourceManager,
    IUsersManager usersManager,
    IUserOptionsManager userOptionsManager,
    IPreambleManager preambleManager,
    IMessageQueryResponseDispatcher messageQueryResponseDispatcher,
    String? botUsername = null) {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly ConcurrentDictionary<Int64, Byte> _usersRequestedCustomPreambleRegistration = new();

    /// <summary>
    /// Username resolved with <c>GetMe</c> at startup. When it is unknown, commands with
    /// an <c>@name</c> suffix are ignored.
    /// </summary>
    public String? BotUsername { get; set; } = botUsername;

    public IReadOnlyCollection<Int64> UsersRequestedCustomPreambleRegistration => _usersRequestedCustomPreambleRegistration.Keys.ToList();

    /// <summary>
    /// Returns <c>true</c> when the update was a command or an ignored slash command, so
    /// the caller must not treat the text as an expression.
    /// </summary>
    public async Task<Boolean> TryHandleCommandAsync(Update update, CancellationToken cancellationToken = default) {
        if (update.Type != UpdateType.Message || update.Message is not { Text: { } text }) {
            return false;
        }

        String? command = ExtractCommand(text, this.BotUsername);
        if (command is null) {
            if (text.StartsWith('/')) {
                logger.Debug("Ignored an unknown command or a command addressed to another bot: " + text);
                return true;
            }

            return false;
        }

        switch (command) {
            case "start":
                await this.OnStart(update, cancellationToken);
                return true;
            case "abort":
                await this.OnAbort(update, cancellationToken);
                return true;
            case "help":
                await this.OnHelp(update, cancellationToken);
                return true;
            case "setcustompreamble":
                await this.OnSetCustomPreamble(update, cancellationToken);
                return true;
            case "getmypreamble":
                await this.OnGetMyPreamble(update, cancellationToken);
                return true;
            case "getdefaultpreamble":
                await this.OnGetDefaultPreamble(update, cancellationToken);
                return true;
            case "setcodeincaptionon":
                this.OnSetCodeInCaptionOn(update);
                return true;
            case "setcodeincaptionoff":
                this.OnSetCodeInCaptionOff(update);
                return true;
            case "setdpi":
                await this.OnSetDpi(update, cancellationToken);
                return true;
            case "setengine":
                await this.OnSetEngine(update, cancellationToken);
                return true;
        }

        logger.Debug("Ignored unknown command: " + command);
        return true;
    }

    public async Task HandleTextMessageAsync(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        Int64 senderId = message.From!.Id;
        if (_usersRequestedCustomPreambleRegistration.ContainsKey(senderId)) {
            logger.Debug("Filtered preamble text message");
            await this.OnPreambleArrived(update, cancellationToken);
            return;
        }

        messageQueryResponseDispatcher.DispatchMessageQueryResponse(message, cancellationToken);
    }

    public async Task OnStart(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        Int64 senderId = message.From!.Id;
        if (!usersManager.IsKnownUser(senderId)) {
            usersManager.AddUser(senderId);
            logger.Debug("Added a new user to database");
        }

        await message.ReplyText(
            bot,
            resourceManager.GetString("greeting_line_one"),
            cancellationToken: cancellationToken);
        using (FileStream f = File.OpenRead("resources/demo.png")) {
            await TelegramRetry.ExecuteAsync(
                token => {
                    f.Position = 0;
                    return bot.SendPhoto(
                        chatId: message.Chat.Id,
                        photo: new InputFileStream(f),
                        cancellationToken: token);
                },
                cancellationToken: cancellationToken);
        }

        await message.ReplyText(
            bot,
            resourceManager.GetString("greeting_line_two"),
            cancellationToken: cancellationToken);
    }

    public async Task OnAbort(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        Int64 senderId = message.From!.Id;
        if (_usersRequestedCustomPreambleRegistration.TryRemove(senderId, out _)) {
            await message.ReplyText(
                bot,
                resourceManager.GetString("preamble_registration_aborted"),
                cancellationToken: cancellationToken);
        } else {
            await message.ReplyText(
                bot,
                resourceManager.GetString("nothing_to_abort"),
                cancellationToken: cancellationToken);
        }
    }

    public async Task OnHelp(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        String helpText = File.ReadAllText("resources/available_commands.html");
        await message.ReplyText(bot, helpText, ParseMode.Html, cancellationToken);
    }

    public async Task OnGetMyPreamble(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        Int64 senderId = message.From!.Id;
        try {
            String preamble = preambleManager.GetPreambleFromDatabase(senderId);
            await message.ReplyText(
                bot,
                resourceManager.GetString("your_preamble_custom") + preamble,
                cancellationToken: cancellationToken);
        } catch (KeyNotFoundException) {
            String preamble = preambleManager.GetDefaultPreamble();
            await message.ReplyText(
                bot,
                resourceManager.GetString("your_preamble_default") + preamble,
                cancellationToken: cancellationToken);
        }
    }

    public async Task OnGetDefaultPreamble(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        String preamble = preambleManager.GetDefaultPreamble();
        await message.ReplyText(
            bot,
            resourceManager.GetString("default_preamble") + preamble,
            cancellationToken: cancellationToken);
    }

    public async Task OnSetCustomPreamble(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        _usersRequestedCustomPreambleRegistration[message.From!.Id] = 0;
        await message.ReplyText(
            bot,
            resourceManager.GetString("register_preamble"),
            cancellationToken: cancellationToken);
    }

    public async Task OnPreambleArrived(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        String preamble = message.Text!;
        Int64 senderId = message.From!.Id;
        await message.ReplyText(
            bot,
            resourceManager.GetString("checking_preamble"),
            cancellationToken: cancellationToken);
        TeXEngine engine = userOptionsManager.GetEngineOption(senderId);
        (Boolean valid, String preambleErrorMessage) = preambleManager.ValidatePreamble(
            preamble,
            engine,
            cancellationToken);
        if (valid) {
            logger.Debug($"Registering preamble for user {senderId}");
            preambleManager.PutPreambleToDatabase(senderId, preamble);
            await message.ReplyText(
                bot,
                resourceManager.GetString("preamble_registered"),
                cancellationToken: cancellationToken);
            _usersRequestedCustomPreambleRegistration.TryRemove(senderId, out _);
        } else {
            await message.ReplyText(bot, preambleErrorMessage, cancellationToken: cancellationToken);
        }
    }

    public void OnSetCodeInCaptionOn(Update update) {
        Int64 userId = update.Message!.From!.Id;
        userOptionsManager.SetCodeInCaptionOption(userId, true);
    }

    public void OnSetCodeInCaptionOff(Update update) {
        Int64 userId = update.Message!.From!.Id;
        userOptionsManager.SetCodeInCaptionOption(userId, false);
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

            if (dpi is < 100 or > 1000) {
                throw new ValueException("Incorrect dpi value");
            }

            userOptionsManager.SetDpiOption(userId, dpi);
            await message.ReplyText(
                bot,
                StringFormatting.Format(resourceManager.GetString("dpi_set"), dpi),
                cancellationToken: cancellationToken);
        } catch (ValueException) {
            await message.ReplyText(
                bot,
                resourceManager.GetString("dpi_value_error"),
                cancellationToken: cancellationToken);
        }
    }

    public async Task OnSetEngine(Update update, CancellationToken cancellationToken = default) {
        Message message = update.Message!;
        Int64 userId = message.From!.Id;
        String? value = ExtractCommandArgument(message.Text!);

        if (value is not null && value.Equals("default", StringComparison.OrdinalIgnoreCase)) {
            userOptionsManager.SetEngineOption(userId, null);
            TeXEngine defaultEngine = userOptionsManager.GetEngineOption(userId);
            await message.ReplyText(
                bot,
                StringFormatting.Format(
                    resourceManager.GetString("engine_reset"),
                    defaultEngine.DisplayName()),
                cancellationToken: cancellationToken);
            return;
        }

        if (!TeXEngineExtensions.TryParse(value, out TeXEngine engine)) {
            await message.ReplyText(
                bot,
                resourceManager.GetString("engine_value_error"),
                cancellationToken: cancellationToken);
            return;
        }

        userOptionsManager.SetEngineOption(userId, engine);
        await message.ReplyText(
            bot,
            StringFormatting.Format(
                resourceManager.GetString("engine_set"),
                engine.DisplayName()),
            cancellationToken: cancellationToken);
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
