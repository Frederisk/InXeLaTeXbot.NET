using Telegram.Bot.Types;

namespace InXeLaTeXbot.Telegram;

public interface IInlineQueryResponseDispatcher {
    void DispatchInlineQueryResponse(InlineQuery inlineQuery, CancellationToken cancellationToken = default);
}
