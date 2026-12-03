using Moq;

using InXeLaTeXbot.Configuration;
using InXeLaTeXbot.Data;
using InXeLaTeXbot.Infrastructure;
using InXeLaTeXbot.Resources;
using InXeLaTeXbot.Telegram;
using InXeLaTeXbot.Tests.Support;
using InXeLaTeXbot.TeX;

using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace InXeLaTeXbot.Tests.Telegram;

public sealed class MessageCommandHandlerTest {
    private readonly RecordingTelegramBotClient _bot = new();
    private readonly Mock<IUsersManager> _usersManager = new();
    private readonly Mock<IUserOptionsManager> _userOptionsManager = new();
    private readonly Mock<IPreambleManager> _preambleManager = new();
    private readonly Mock<IMessageQueryResponseDispatcher> _messageQueryResponseDispatcher = new();
    private readonly ResourceManager _resourceManager = new();
    private readonly MessageCommandHandler _sut;

    public MessageCommandHandlerTest() {
        _bot.ResponseFactory = _ => new Message();

        _sut = new MessageCommandHandler(
            _bot,
            _resourceManager,
            _usersManager.Object,
            _userOptionsManager.Object,
            _preambleManager.Object,
            _messageQueryResponseDispatcher.Object,
            botUsername: "InXeLaTeXbot");
    }

    [Fact]
    public async Task TestOnStart() {
        _usersManager
            .Setup(manager => manager.IsKnownUser(273230920))
            .Returns(true);

        await _sut.OnStart(TestEnvironment.CreateMessageUpdate(273230920, "/start"));
        _usersManager.Verify(
            manager => manager.AddUser(It.IsAny<Int64>()),
            Times.Never);

        await _sut.OnStart(TestEnvironment.CreateMessageUpdate(999, "/start"));
        _usersManager.Verify(
            manager => manager.AddUser(999),
            Times.Once);
    }

    [Fact]
    public async Task TestOnStartUsesChatIdForPhoto() {
        Update update = new() {
            Message = new Message {
                Id = 1,
                From = new User { Id = 999 },
                Chat = new Chat { Id = -1001234567890, Type = ChatType.Group },
                Text = "/start",
            },
        };

        await _sut.OnStart(update);

        SendPhotoRequest? photoRequest = _bot.FindLastRequest<SendPhotoRequest>();
        Assert.NotNull(photoRequest);
        Assert.Equal(-1001234567890, photoRequest!.ChatId!.Identifier);
    }

    [Fact]
    public async Task TestSetDpiWithBotSuffix() {
        Assert.True(await _sut.TryHandleCommandAsync(
            TestEnvironment.CreateMessageUpdate(115, "/setdpi@InXeLaTeXbot 600")));

        _userOptionsManager.Verify(manager => manager.SetDpiOption(115, 600), Times.Once);
        Assert.Contains(
            _bot.FindRequests<SendMessageRequest>(),
            request => request.Text == "DPI was set to 600.");
    }

    [Fact]
    public async Task TestCommandForAnotherBotIsIgnored() {
        Assert.True(await _sut.TryHandleCommandAsync(
            TestEnvironment.CreateMessageUpdate(115, "/setdpi@OtherBot 600")));

        _userOptionsManager.Verify(
            manager => manager.SetDpiOption(It.IsAny<Int64>(), It.IsAny<Int64>()),
            Times.Never);
        _messageQueryResponseDispatcher.Verify(
            dispatcher => dispatcher.DispatchMessageQueryResponse(It.IsAny<Message>()),
            Times.Never);
    }

    [Fact]
    public async Task TestCommandUsernameIsCaseInsensitive() {
        Assert.True(await _sut.TryHandleCommandAsync(
            TestEnvironment.CreateMessageUpdate(115, "/setdpi@inxelatexbot 500")));

        _userOptionsManager.Verify(manager => manager.SetDpiOption(115, 500), Times.Once);
    }

    [Fact]
    public async Task TestUnknownCommandIsNotRendered() {
        Assert.True(await _sut.TryHandleCommandAsync(
            TestEnvironment.CreateMessageUpdate(115, "/unknown")));

        _messageQueryResponseDispatcher.Verify(
            dispatcher => dispatcher.DispatchMessageQueryResponse(It.IsAny<Message>()),
            Times.Never);
    }

    [Fact]
    public async Task TestIncorrectPreambleRegistration() {
        Int64 maxPreambleLength = new BotSettings().MaxPreambleLength;
        String tooLongPreamble = new('x', (Int32)maxPreambleLength + 1);
        String expectedMessage = StringFormatting.Format(
            _resourceManager.GetString("preamble_too_long"),
            maxPreambleLength);

        _preambleManager
            .Setup(manager => manager.ValidatePreamble(tooLongPreamble, It.IsAny<TeXEngine>()))
            .Returns((false, expectedMessage));

        Update update = TestEnvironment.CreateMessageUpdate(115, "/setcustompreamble");
        await _sut.OnSetCustomPreamble(update);

        Update preambleUpdate = TestEnvironment.CreateMessageUpdate(115, tooLongPreamble);
        await _sut.OnPreambleArrived(preambleUpdate);
        Assert.Contains(
            _bot.FindRequests<SendMessageRequest>(),
            request => request.Text == expectedMessage);

        Assert.Contains(115L, _sut.UsersRequestedCustomPreambleRegistration);
        await _sut.OnAbort(update);
        Assert.DoesNotContain(115L, _sut.UsersRequestedCustomPreambleRegistration);
    }

    [Fact]
    public async Task TestCorrectPreambleRegistration() {
        _preambleManager
            .Setup(manager => manager.ValidatePreamble(It.IsAny<String>(), It.IsAny<TeXEngine>()))
            .Returns((true, String.Empty));

        Update update = TestEnvironment.CreateMessageUpdate(115, "/setcustompreamble");
        await _sut.OnSetCustomPreamble(update);
        await _sut.OnSetCustomPreamble(update);

        Update preambleUpdate = TestEnvironment.CreateMessageUpdate(115, "\\documentclass{article}");
        await _sut.OnPreambleArrived(preambleUpdate);

        _preambleManager.Verify(
            manager => manager.PutPreambleToDatabase(115, "\\documentclass{article}"),
            Times.Once);
    }

    [Fact]
    public async Task TestDoublePreambleSetup() {
        Update update = TestEnvironment.CreateMessageUpdate(115, "/setcustompreamble");
        await _sut.OnSetCustomPreamble(update);
        await _sut.OnSetCustomPreamble(update);

        Assert.Contains(115L, _sut.UsersRequestedCustomPreambleRegistration);
        await _sut.OnAbort(update);
        Assert.DoesNotContain(115L, _sut.UsersRequestedCustomPreambleRegistration);
    }

    [Fact]
    public async Task TestPreambleSetupAndEventConsumed() {
        _preambleManager
            .Setup(manager => manager.ValidatePreamble(It.IsAny<String>(), It.IsAny<TeXEngine>()))
            .Returns((true, String.Empty));

        Update update = TestEnvironment.CreateMessageUpdate(115, "/setcustompreamble");
        await _sut.OnSetCustomPreamble(update);

        Update preambleUpdate = TestEnvironment.CreateMessageUpdate(115, "TEST");
        await _sut.HandleTextMessageAsync(preambleUpdate);

        _preambleManager.Verify(
            manager => manager.PutPreambleToDatabase(115, "TEST"),
            Times.Once);
        _messageQueryResponseDispatcher.Verify(
            dispatcher => dispatcher.DispatchMessageQueryResponse(It.IsAny<Message>()),
            Times.Never);
    }

    [Fact]
    public async Task TestDispatchExpressionMessage() {
        Update update = TestEnvironment.CreateMessageUpdate(115, "TEST");

        await _sut.HandleTextMessageAsync(update);

        _messageQueryResponseDispatcher.Verify(
            dispatcher => dispatcher.DispatchMessageQueryResponse(update.Message!),
            Times.Once);
    }

    [Fact]
    public async Task TestSetEngine() {
        Assert.True(await _sut.TryHandleCommandAsync(
            TestEnvironment.CreateMessageUpdate(115, "/setengine lualatex")));

        _userOptionsManager.Verify(
            manager => manager.SetEngineOption(115, TeXEngine.LuaLaTeX),
            Times.Once);
        Assert.Contains(
            _bot.FindRequests<SendMessageRequest>(),
            request => request.Text == "TeX engine set to LuaLaTeX.");
    }

    [Fact]
    public async Task TestResetEngine() {
        _userOptionsManager
            .Setup(manager => manager.GetEngineOption(115))
            .Returns(TeXEngine.XeLaTeX);

        Assert.True(await _sut.TryHandleCommandAsync(
            TestEnvironment.CreateMessageUpdate(115, "/setengine default")));

        _userOptionsManager.Verify(
            manager => manager.SetEngineOption(115, null),
            Times.Once);
        Assert.Contains(
            _bot.FindRequests<SendMessageRequest>(),
            request => request.Text == "TeX engine reset to the bot default (XeLaTeX).");
    }

    [Fact]
    public async Task TestSetEngineRejectsUnknownEngine() {
        Assert.True(await _sut.TryHandleCommandAsync(
            TestEnvironment.CreateMessageUpdate(115, "/setengine klingon")));

        _userOptionsManager.Verify(
            manager => manager.SetEngineOption(It.IsAny<Int64>(), It.IsAny<TeXEngine?>()),
            Times.Never);
        Assert.Contains(
            _bot.FindRequests<SendMessageRequest>(),
            request => request.Text == _resourceManager.GetString("engine_value_error"));
    }
}
