using System.ComponentModel;

using Moq;

using InXeLaTeXbot.Configuration;
using InXeLaTeXbot.Data;
using InXeLaTeXbot.Infrastructure;
using InXeLaTeXbot.Resources;
using InXeLaTeXbot.Tests.Support;
using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Tests.TeX;

public sealed class PreambleManagerTest : IDisposable {
    private readonly ResourceManager _resourceManager = new();
    private readonly Mock<IProcessRunner> _processRunner = new();
    private readonly FixedSettingsProvider _settingsProvider = new();
    private readonly String _userDataFile;
    private readonly PreambleManager _sut;

    public PreambleManagerTest() {
        _userDataFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xml");
        _sut = new PreambleManager(
            _resourceManager,
            new UserDataStore(_userDataFile),
            _settingsProvider,
            _processRunner.Object);
    }

    [Fact]
    public void TestPreambleStorage() {
        _sut.PutPreambleToDatabase(115, "\\documentclass{article}");

        Assert.Equal("\\documentclass{article}", _sut.GetPreambleFromDatabase(115));
        Assert.Throws<KeyNotFoundException>(() => _sut.GetPreambleFromDatabase(116));
    }

    [RequiresCommandsFact("xelatex")]
    [Trait("Category", "Integration")]
    public void TestValidatePreamble() {
        PreambleManager sut = new(_resourceManager);

        Assert.Equal((true, String.Empty), sut.ValidatePreamble(sut.GetDefaultPreamble(), TeXEngine.XeLaTeX));

        String incorrectPreamble = @"\documentclass[12pt]{article}\usepackage{mathbb}";
        (Boolean valid, String message) = sut.ValidatePreamble(incorrectPreamble, TeXEngine.XeLaTeX);
        Assert.False(valid);
        Assert.StartsWith(_resourceManager.GetString("preamble_invalid"), message);
        Assert.Contains("! ", message);

        String tooLongPreamble = new('x', (Int32)_settingsProvider.Current.MaxPreambleLength + 1);
        String tooLongMessage = StringFormatting.Format(
            _resourceManager.GetString("preamble_too_long"),
            _settingsProvider.Current.MaxPreambleLength);
        Assert.Equal(
            (false, tooLongMessage),
            sut.ValidatePreamble(tooLongPreamble, TeXEngine.XeLaTeX));
    }

    [Theory]
    [InlineData(TeXEngine.XeLaTeX, "xelatex", "-no-pdf")]
    [InlineData(TeXEngine.LuaLaTeX, "lualatex", "--draftmode")]
    [InlineData(TeXEngine.PdfLaTeX, "pdflatex", "-draftmode")]
    public void TestValidatePreambleUsesSelectedEngine(
        TeXEngine engine,
        String commandName,
        String noOutputArgument) {
        _processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Returns(String.Empty);

        Assert.Equal((true, String.Empty), _sut.ValidatePreamble(_sut.GetDefaultPreamble(), engine));

        _processRunner.Verify(
            runner => runner.Run(
                commandName,
                It.Is<IReadOnlyList<String>>(arguments =>
                    arguments.Count == 6
                    && arguments[0] == "-interaction=nonstopmode"
                    && arguments[1] == noOutputArgument
                    && arguments[2] == "-halt-on-error"
                    && arguments[3] == "-output-directory"
                    && arguments[4] == "./build"
                    && arguments[5].StartsWith("./build/validate_preamble_", StringComparison.Ordinal)
                    && arguments[5].EndsWith(".tex", StringComparison.Ordinal)),
                null,
                TimeSpan.FromSeconds(PreambleManager.PREAMBLE_VALIDATION_TIMEOUT),
                true),
            Times.Once);
    }

    [Fact]
    public void TestValidatePreambleHandlesMissingEngine() {
        _processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Throws(new Win32Exception());

        (Boolean valid, String message) = _sut.ValidatePreamble("x", TeXEngine.LuaLaTeX);

        Assert.False(valid);
        Assert.Contains("LuaLaTeX", message);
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
        Assert.Equal((false, expectedMessage), _sut.ValidatePreamble(_sut.GetDefaultPreamble(), TeXEngine.XeLaTeX));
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
            .Callback<String, IReadOnlyList<String>, IReadOnlyDictionary<String, String?>?, TimeSpan?, Boolean, CancellationToken>(
                (_, arguments, _, _, _, _) => {
                    String texPath = arguments[^1];
                    File.WriteAllText(
                        Path.ChangeExtension(texPath, ".log"),
                        "! Missing something\nnext line\n");
                })
            .Throws(new CalledProcessException(1, String.Empty));

        (Boolean valid, String message) = _sut.ValidatePreamble(_sut.GetDefaultPreamble(), TeXEngine.XeLaTeX);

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
            .Callback<String, IReadOnlyList<String>, IReadOnlyDictionary<String, String?>?, TimeSpan?, Boolean, CancellationToken>(
                (_, arguments, _, _, _, _) => {
                    String texPath = arguments[^1];
                    File.WriteAllText(
                        Path.ChangeExtension(texPath, ".log"),
                        "No LaTeX error marker here\n");
                })
            .Throws(new CalledProcessException(1, String.Empty));

        (Boolean valid, String message) = _sut.ValidatePreamble(_sut.GetDefaultPreamble(), TeXEngine.XeLaTeX);

        Assert.False(valid);
        Assert.Equal(_resourceManager.GetString("preamble_invalid"), message);
    }

    [Fact]
    public void TestValidatePreambleWithoutLogFileDoesNotThrow() {
        _processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Throws(new CalledProcessException(1, String.Empty));

        (Boolean valid, String message) = _sut.ValidatePreamble(_sut.GetDefaultPreamble(), TeXEngine.XeLaTeX);

        Assert.False(valid);
        Assert.Equal(_resourceManager.GetString("preamble_invalid"), message);
    }

    public void Dispose() {
        if (File.Exists(_userDataFile)) {
            File.Delete(_userDataFile);
        }
    }

    private sealed class FixedSettingsProvider : ISettingsProvider {
        public BotSettings Current { get; } = new();
    }
}
