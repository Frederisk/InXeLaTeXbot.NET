using Moq;

using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace InXeLaTeXbot.Tests;

public sealed class MessageQueryResponseDispatcherTest {
    private readonly Mock<ILatexConverter> _latexConverter = new();
    private readonly RecordingTelegramBotClient _bot = new();
    private readonly MessageQueryResponseDispatcher _sut;

    public MessageQueryResponseDispatcherTest() {
        _sut = new MessageQueryResponseDispatcher(_bot, _latexConverter.Object, new ResourceManager());
    }

    [Fact]
    public async Task TestRespondToMessageQuery() {
        Message message = new() {
            Id = 111,
            From = new User { Id = 115 },
            Chat = new Chat { Id = 115 },
            Text = "$x^2$",
        };

        _latexConverter
            .Setup(converter => converter.ConvertExpression(
                It.IsAny<String>(),
                It.IsAny<Int64>(),
                It.IsAny<String>(),
                It.IsAny<Boolean>()))
            .Returns((new MemoryStream(), new MemoryStream()));

        await _sut.RespondToMessageQuery(message);

        SendPhotoRequest? photoRequest = _bot.FindLastRequest<SendPhotoRequest>();
        Assert.NotNull(photoRequest);
        Assert.Equal(message.Chat.Id, photoRequest!.ChatId!.Identifier);
        Assert.Single(_bot.FindRequests<SendDocumentRequest>());
    }
}
