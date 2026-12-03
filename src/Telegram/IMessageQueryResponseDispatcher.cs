using Telegram.Bot.Types;

namespace InXeLaTeXbot.Telegram;

public interface IMessageQueryResponseDispatcher {
    void DispatchMessageQueryResponse(Message message, CancellationToken cancellationToken = default);
}
