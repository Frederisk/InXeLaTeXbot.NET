using Moq;

using InXeLaTeXbot.Resources;
using InXeLaTeXbot.Telegram;
using InXeLaTeXbot.Tests.Support;
using InXeLaTeXbot.TeX;

using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace InXeLaTeXbot.Tests.Telegram;

public sealed class MessageQueryResponseDispatcherTest {
    private readonly Mock<ITeXConverter> _texConverter = new();
    private readonly RecordingTelegramBotClient _bot = new();
    private readonly MessageQueryResponseDispatcher _sut;

    public MessageQueryResponseDispatcherTest() {
        _sut = new MessageQueryResponseDispatcher(_bot, _texConverter.Object, new ResourceManager());
    }

    [Fact]
    public async Task TestRespondToMessageQuery() {
        Message message = new() {
            Id = 111,
            From = new User { Id = 115 },
            Chat = new Chat { Id = 115 },
            Text = "$x^2$",
        };

        _texConverter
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

    [Fact]
    public async Task TestRespondToMessageQueryDisposesStreams() {
        Message message = new() {
            Id = 111,
            From = new User { Id = 115 },
            Chat = new Chat { Id = 115 },
            Text = "$x^2$",
        };
        TrackingMemoryStream imageStream = new();
        TrackingMemoryStream pdfStream = new();

        _texConverter
            .Setup(converter => converter.ConvertExpression(
                It.IsAny<String>(),
                It.IsAny<Int64>(),
                It.IsAny<String>(),
                It.IsAny<Boolean>()))
            .Returns((imageStream, pdfStream));

        await _sut.RespondToMessageQuery(message);

        Assert.True(imageStream.Disposed);
        Assert.True(pdfStream.Disposed);
    }
}
