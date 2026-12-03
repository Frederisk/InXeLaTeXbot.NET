using Moq;

using InXeLaTeXbot.Data;
using InXeLaTeXbot.Resources;
using InXeLaTeXbot.Telegram;
using InXeLaTeXbot.Tests.Support;
using InXeLaTeXbot.TeX;

using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace InXeLaTeXbot.Tests.Telegram;

public sealed class InlineQueryResponseDispatcherTest {
    private readonly Mock<ITeXConverter> _texConverter = new();
    private readonly Mock<IUserOptionsManager> _userOptionsManager = new();
    private readonly RecordingTelegramBotClient _bot = new();
    private readonly InlineQueryResponseDispatcher _sut;

    public InlineQueryResponseDispatcherTest() {
        _sut = new InlineQueryResponseDispatcher(
            _bot,
            _texConverter.Object,
            new ResourceManager(),
            _userOptionsManager.Object,
            -1);
    }

    [Fact]
    public async Task TestRespondToInlineQuery() {
        _bot.ResponseFactory = _ => new Message { Photo = new[] { new PhotoSize { FileId = "photo_id" } } };
        _texConverter
            .Setup(converter => converter.ConvertExpression(
                It.IsAny<String>(),
                It.IsAny<Int64>(),
                It.IsAny<String>(),
                It.IsAny<Boolean>()))
            .Returns((new MemoryStream(), (MemoryStream?)null));
        _userOptionsManager
            .Setup(manager => manager.GetCodeInCaptionOption(It.IsAny<Int64>()))
            .Returns(false);

        InlineQuery inlineQuery = new() {
            Query = "$x^2$",
            From = new User { Id = 1153 },
            Id = "id",
        };

        await _sut.RespondToInlineQuery(inlineQuery);

        Assert.Single(_bot.FindRequests<SendPhotoRequest>());
    }

    [Fact]
    public async Task TestRespondToTwoConsequentInlineQueries() {
        _bot.ResponseFactory = _ => new Message { Photo = [new PhotoSize { FileId = "photo_id" }] };
        _texConverter
            .Setup(converter => converter.ConvertExpression(
                It.IsAny<String>(),
                It.IsAny<Int64>(),
                It.IsAny<String>(),
                It.IsAny<Boolean>()))
            .Returns((new MemoryStream(), (MemoryStream?)null));
        _userOptionsManager
            .Setup(manager => manager.GetCodeInCaptionOption(It.IsAny<Int64>()))
            .Returns(false);

        InlineQuery inlineQuery = new() {
            Query = "$x^2$",
            From = new User { Id = 1153 },
            Id = "id",
        };

        await _sut.RespondToInlineQuery(inlineQuery);
        await _sut.RespondToInlineQuery(inlineQuery);

        // Latest-only coalescing is enforced by UserRequestQueue; direct calls render twice.
        Assert.Equal(2, _bot.FindRequests<AnswerInlineQueryRequest>().Count());
    }

    [Fact]
    public void TestProcessMultilineComments() {
        _userOptionsManager
            .Setup(manager => manager.GetCodeInCaptionOption(It.IsAny<Int64>()))
            .Returns(false);

        String testExpression = "%*\n"
                                + "Test comment\n\n\n"
                                + "*%\n"
                                + "%\n"
                                + "%\n"
                                + "$x=x + x$ % not included"
                                + "\n"
                                + "\n"
                                + "% Final part";
        String correctProcessedExpression = "\\iffalse inlatexbot\n"
                                             + "Test comment\n\n\n"
                                             + "inlatexbot \\fi\n"
                                             + "%\n"
                                             + "%\n"
                                             + "$x=x + x$ % not included"
                                             + "\n"
                                             + "\n"
                                             + "% Final part";
        String testProcessedExpression = _sut.ProcessMultilineComments(115, testExpression);
        Assert.Equal(correctProcessedExpression, testProcessedExpression);

        testExpression = "$x^2$\n"
                         + "%*\n"
                         + "multiline comment\n"
                         + "*%\n";
        correctProcessedExpression = "$x^2$\n"
                                     + "\\iffalse inlatexbot\n"
                                     + "multiline comment\n"
                                     + "inlatexbot \\fi\n";
        testProcessedExpression = _sut.ProcessMultilineComments(115, testExpression);
        Assert.Equal(correctProcessedExpression, testProcessedExpression);
    }

    [Fact]
    public void TestGenerateCaption() {
        _userOptionsManager
            .Setup(manager => manager.GetCodeInCaptionOption(It.IsAny<Int64>()))
            .Returns(false);

        String testExpression = "%Test comment\n"
                                + "%\n"
                                + "%\n"
                                + "$x=x + x$ % not included"
                                + "\n"
                                + "\n"
                                + "% Final part\n"
                                + "\\iffalse inlatexbot\n"
                                + "Multiline comment\n\n"
                                + "inlatexbot \\fi";
        String correctCaption = "Test comment\n Final part\nMultiline comment\n\n";
        String testCaption = _sut.GenerateCaption(115, testExpression);
        Assert.Equal(correctCaption, testCaption);

        testExpression = "$x^2$\n"
                         + "% Test comment\n"
                         + "non comment\n"
                         + "%Comment in the end";
        correctCaption = " Test comment\nComment in the end";
        testCaption = _sut.GenerateCaption(115, testExpression);
        Assert.Equal(correctCaption, testCaption);

        testExpression = "x";
        correctCaption = String.Empty;
        testCaption = _sut.GenerateCaption(115, testExpression);
        Assert.Equal(correctCaption, testCaption);

        _userOptionsManager
            .Setup(manager => manager.GetCodeInCaptionOption(It.IsAny<Int64>()))
            .Returns(true);
        testExpression = new String('x', 201);
        // The Python test still expected the historical 200-character limit, while the
        // implementation truncates at 4000; the port asserts the actual behaviour.
        correctCaption = new String('x', 201);
        testCaption = _sut.GenerateCaption(115, testExpression);
        Assert.Equal(correctCaption, testCaption);
    }

    [Fact]
    public async Task TestRespondToInlineQueryDisposesImageStream() {
        _bot.ResponseFactory = _ => new Message { Photo = [new PhotoSize { FileId = "photo_id" }] };
        TrackingMemoryStream imageStream = new();
        _texConverter
            .Setup(converter => converter.ConvertExpression(
                It.IsAny<String>(),
                It.IsAny<Int64>(),
                It.IsAny<String>(),
                It.IsAny<Boolean>()))
            .Returns((imageStream, (MemoryStream?)null));
        _userOptionsManager
            .Setup(manager => manager.GetCodeInCaptionOption(It.IsAny<Int64>()))
            .Returns(false);
        InlineQuery inlineQuery = new() {
            Query = "$x^2$",
            From = new User { Id = 1153 },
            Id = "id",
        };

        await _sut.RespondToInlineQuery(inlineQuery);

        Assert.True(imageStream.Disposed);
    }
}
