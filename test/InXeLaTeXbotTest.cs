using Moq;

using Telegram.Bot.Types;

namespace InXeLaTeXbot.Tests;

public sealed class InXeLaTeXbotTest {
    private readonly RecordingTelegramBotClient _bot = new();
    private readonly Mock<IUsersManager> _usersManager = new();
    private readonly Mock<IUserOptionsManager> _userOptionsManager = new();
    private readonly Mock<IPreambleManager> _preambleManager = new();
    private readonly Mock<IInlineQueryResponseDispatcher> _inlineQueryResponseDispatcher = new();
    private readonly Mock<IMessageQueryResponseDispatcher> _messageQueryResponseDispatcher = new();
    private readonly InXeLaTeXbot _sut;

    public InXeLaTeXbotTest() {
        _bot.ResponseFactory = _ => new Message();

        _sut = new InXeLaTeXbot(
            _bot,
            usersManager: _usersManager.Object,
            userOptionsManager: _userOptionsManager.Object,
            preambleManager: _preambleManager.Object,
            inlineQueryResponseDispatcher: _inlineQueryResponseDispatcher.Object,
            messageQueryResponseDispatcher: _messageQueryResponseDispatcher.Object,
            botUsername: "InXeLaTeXbot");
    }

    [Fact]
    public async Task TestDispatchExpressionMessage() {
        await _sut.DispatchUpdate(TestEnvironment.CreateMessageUpdate(115, "TEST"));

        _messageQueryResponseDispatcher.Verify(
            dispatcher => dispatcher.DispatchMessageQueryResponse(It.IsAny<Message>()),
            Times.Once);
    }

    [Fact]
    public async Task TestDispatchCommand() {
        await _sut.DispatchUpdate(TestEnvironment.CreateMessageUpdate(115, "/setengine lualatex"));

        _userOptionsManager.Verify(
            manager => manager.SetEngineOption(115, TeXEngine.LuaLaTeX),
            Times.Once);
        _messageQueryResponseDispatcher.Verify(
            dispatcher => dispatcher.DispatchMessageQueryResponse(It.IsAny<Message>()),
            Times.Never);
    }

    [Fact]
    public async Task TestDispatchCommandForAnotherBotIsIgnored() {
        await _sut.DispatchUpdate(
            TestEnvironment.CreateMessageUpdate(115, "/setdpi@OtherBot 600"));

        _userOptionsManager.Verify(
            manager => manager.SetDpiOption(It.IsAny<Int64>(), It.IsAny<Int64>()),
            Times.Never);
        _messageQueryResponseDispatcher.Verify(
            dispatcher => dispatcher.DispatchMessageQueryResponse(It.IsAny<Message>()),
            Times.Never);
    }

    [Fact]
    public void TestOnInlineQuery() {
        Update update = new() {
            InlineQuery = new InlineQuery {
                Query = "$x^2$",
                From = new User { Id = 1151 },
                Id = "id",
            },
        };

        _sut.OnInlineQuery(update);

        _inlineQueryResponseDispatcher.Verify(
            dispatcher => dispatcher.DispatchInlineQueryResponse(update.InlineQuery),
            Times.Once);
    }
}
