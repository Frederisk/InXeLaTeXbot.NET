using Telegram.Bot.Types;

namespace InXeLaTeXbot;

public interface IInlineQueryResponseDispatcher {
    void DispatchInlineQueryResponse(InlineQuery inlineQuery, CancellationToken cancellationToken = default);
}
