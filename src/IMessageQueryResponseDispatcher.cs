using Telegram.Bot.Types;

namespace InXeLaTeXbot;

public interface IMessageQueryResponseDispatcher {
    void DispatchMessageQueryResponse(Message message, CancellationToken cancellationToken = default);
}
