using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace InXeLaTeXbot.Telegram;

/// <summary>
/// Counterpart of python-telegram-bot's <c>Message.reply_text</c>, which replied to the
/// message by default.
/// </summary>
public static class MessageExtensions {
    public static Task<Message> ReplyText(
        this Message message,
        ITelegramBotClient bot,
        String text,
        ParseMode parseMode = ParseMode.None,
        CancellationToken cancellationToken = default) {
        return TelegramRetry.ExecuteAsync(
            token => bot.SendMessage(
                chatId: message.Chat.Id,
                text: text,
                parseMode: parseMode,
                replyParameters: new ReplyParameters { MessageId = message.MessageId },
                cancellationToken: token),
            cancellationToken: cancellationToken);
    }
}
