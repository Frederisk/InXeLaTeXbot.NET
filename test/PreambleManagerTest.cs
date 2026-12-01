using Moq;

namespace InXeLaTeXbot.Tests;

public sealed class PreambleManagerTest {
    private readonly ResourceManager _resourceManager = new();
    private readonly Mock<IProcessRunner> _processRunner = new();
    private readonly PreambleManager _sut;

    public PreambleManagerTest() {
        _sut = new PreambleManager(_resourceManager, "./resources/preambles.json", _processRunner.Object);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void TestValidatePreamble() {
        PreambleManager sut = new(_resourceManager);

        Assert.Equal((true, String.Empty), sut.ValidatePreamble(sut.GetDefaultPreamble()));

        String incorrectPreamble = @"\documentclass[12pt]{article}\usepackage{mathbb}";
        Assert.Equal(
            (false, _resourceManager.GetString("preamble_invalid") + "\n! LaTeX Error: File `mathbb.sty' not found.\n"),
            sut.ValidatePreamble(incorrectPreamble));

        String tooLongPreamble = new('x', (Int32)_resourceManager.GetNumber("max_preamble_length") + 1);
        String message = StringFormatting.Format(
            _resourceManager.GetString("preamble_too_long"),
            _resourceManager.GetNumber("max_preamble_length"));
        Assert.Equal((false, message), sut.ValidatePreamble(tooLongPreamble));
    }

    [Fact]
    public void TestValidatePreambleUsesXeLaTeXOptions() {
        _processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Returns(String.Empty);

        Assert.Equal((true, String.Empty), _sut.ValidatePreamble(_sut.GetDefaultPreamble()));

        _processRunner.Verify(
            runner => runner.Run(
                "xelatex",
                It.Is<IReadOnlyList<String>>(arguments => arguments.SequenceEqual(new[]
                {
                    "-interaction=nonstopmode",
                    "-no-pdf",
                    "-halt-on-error",
                    "-output-directory",
                    "./build",
                    "./build/validate_preamble.tex",
                })),
                null,
                TimeSpan.FromSeconds(PreambleManager.PREAMBLE_VALIDATION_TIMEOUT),
                true),
            Times.Once);
    }

    [Fact]
    public void TestValidatePreambleHandlesTimeout() {
        _processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Throws(new TimeoutExpiredException(TimeSpan.FromSeconds(PreambleManager.PREAMBLE_VALIDATION_TIMEOUT)));

        String expectedMessage = StringFormatting.Format(
            _resourceManager.GetString("preamble_timeout"),
            PreambleManager.PREAMBLE_VALIDATION_TIMEOUT);
        Assert.Equal((false, expectedMessage), _sut.ValidatePreamble(_sut.GetDefaultPreamble()));
    }

    [Fact]
    public void TestValidatePreambleUsesLogErrorLines() {
        _processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Throws(new CalledProcessException(1, String.Empty));
        File.WriteAllText("./build/validate_preamble.log", "! Missing something\nnext line\n");

        (Boolean valid, String message) = _sut.ValidatePreamble(_sut.GetDefaultPreamble());

        Assert.False(valid);
        Assert.Equal(_resourceManager.GetString("preamble_invalid") + "\n! Missing something\nnext line", message);
    }

    [Fact]
    public void TestValidatePreambleWithoutErrorLineDoesNotThrow() {
        _processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Throws(new CalledProcessException(1, String.Empty));
        File.WriteAllText("./build/validate_preamble.log", "No LaTeX error marker here\n");

        (Boolean valid, String message) = _sut.ValidatePreamble(_sut.GetDefaultPreamble());

        Assert.False(valid);
        Assert.Equal(_resourceManager.GetString("preamble_invalid"), message);
    }
}
