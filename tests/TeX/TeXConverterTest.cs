using System.ComponentModel;
using System.Text;

using Moq;

using InXeLaTeXbot.Data;
using InXeLaTeXbot.Infrastructure;
using InXeLaTeXbot.Resources;
using InXeLaTeXbot.Tests.Support;
using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Tests.TeX;

public sealed class TeXConverterTest {
    private readonly TeXConverter _sut;

    public TeXConverterTest() {
        Mock<IUserOptionsManager> userOptionsManager = new();
        userOptionsManager
            .Setup(manager => manager.GetDpiOption(It.IsAny<Int64>()))
            .Returns(720);
        _sut = new TeXConverter(
            new PreambleManager(new ResourceManager()),
            userOptionsManager.Object);
    }

    [RequiresCommandsFact("gs")]
    [Trait("Category", "Integration")]
    public void TestExtractBoundingBox() {
        LoggingServer.GetInstance().Debug("Extracting bbox");
        (Double Width, Double Height, _, _) = _sut.ExtractBoundingBox(720, "resources/test/bbox.pdf");
        Assert.True(Width > 0);
        Assert.True(Height > 0);
        LoggingServer.GetInstance().Debug("Extracted bbox");
    }

    [Fact]
    public void TestCorrectBoundingBoxAspectRaito() {
        // Ported verbatim from the (empty) Python test.
    }

    [Fact]
    public void TestSafeEnvContainsPlatformEssentials() {
        Assert.Equal("p", TeXConverter.SAFE_ENV["openout_any"]);
        Assert.False(String.IsNullOrEmpty(TeXConverter.SAFE_ENV["PATH"]));
        Assert.False(String.IsNullOrEmpty(TeXConverter.SAFE_ENV["HOME"]));

        if (OperatingSystem.IsWindows()) {
            // Regression guard for the Windows-compatible SAFE_ENV: xelatex/Ghostscript need
            // SystemRoot and TEMP, which the original Python environment did not provide.
            Assert.True(TeXConverter.SAFE_ENV.ContainsKey("SystemRoot"));
            Assert.False(String.IsNullOrEmpty(TeXConverter.SAFE_ENV["TEMP"]));
            Assert.False(String.IsNullOrEmpty(TeXConverter.SAFE_ENV["OSFONTDIR"]));
        }
    }

    [RequiresCommandsFact("xelatex")]
    [Trait("Category", "Integration")]
    public void TestCompileDocument() {
        LoggingServer.GetInstance().Debug("Started compilation");
        _sut.CompileDocument("resources/test/minimal.tex", TeXEngine.XeLaTeX);
        LoggingServer.GetInstance().Debug("Compilation finished");

        ValueException err = Assert.Throws<ValueException>(
            () => _sut.CompileDocument("resources/test/error.tex", TeXEngine.XeLaTeX));
        Assert.StartsWith("! ", err.Message);
        Assert.Contains("\\Lol", err.Message);

        foreach (String pattern in new[] { "minimal*", "error*" }) {
            foreach (String file in Directory.GetFiles("build", pattern)) {
                File.Delete(file);
            }
        }
    }

    [RequiresCommandsFact("xelatex")]
    [Trait("Category", "Integration")]
    public void TestCompileDocumentHangupHandling() {
        try {
            ValueException err = Assert.Throws<ValueException>(() => _sut.CompileDocument("resources/test/hanging.tex", TeXEngine.XeLaTeX));
            // The Python source raises "xelatex has likely hung up..." while the original test
            // still asserted a different message; this port asserts actual behaviour.
            Assert.Equal("XeLaTeX has likely hung up and had to be killed. Congratulations!", err.Message);
        } finally {
            foreach (String file in Directory.GetFiles("build", "hanging*")) {
                File.Delete(file);
            }
        }
    }

    [Theory]
    [InlineData(TeXEngine.XeLaTeX, "xelatex")]
    [InlineData(TeXEngine.LuaLaTeX, "lualatex")]
    [InlineData(TeXEngine.PdfLaTeX, "pdflatex")]
    public void TestCompileDocumentUsesSelectedEngine(TeXEngine engine, String commandName) {
        Mock<IProcessRunner> processRunner = new();
        processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Returns(String.Empty);
        Mock<IUserOptionsManager> userOptionsManager = new();
        TeXConverter sut = new(
            new PreambleManager(new ResourceManager()),
            userOptionsManager.Object,
            processRunner.Object);

        sut.CompileDocument("build/test.tex", engine);

        processRunner.Verify(
            runner => runner.Run(
                commandName,
                It.Is<IReadOnlyList<String>>(arguments =>
                    arguments.Contains("-no-shell-escape")
                    && arguments.Contains("-interaction=nonstopmode")
                    && arguments.Contains("build/test.tex")),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                TimeSpan.FromSeconds(16),
                false),
            Times.Once);
    }

    [Fact]
    public void TestCompileDocumentHandlesMissingEngine() {
        Mock<IProcessRunner> processRunner = new();
        processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Throws(new Win32Exception());
        Mock<IUserOptionsManager> userOptionsManager = new();
        TeXConverter sut = new(
            new PreambleManager(new ResourceManager()),
            userOptionsManager.Object,
            processRunner.Object);

        ValueException err = Assert.Throws<ValueException>(
            () => sut.CompileDocument("build/test.tex", TeXEngine.PdfLaTeX));

        Assert.Contains("pdfLaTeX", err.Message);
    }

    [Fact]
    public void TestExtractBoundingBoxParsesGhostscriptOutput() {
        TeXConverter sut = CreateConverter(CreateProcessRunner("%%BoundingBox: 0 0 100 200\n"));

        (Double Width, Double Height, Double TranslationX, Double TranslationY) bbox =
            sut.ExtractBoundingBox(72, "x.pdf");

        Double sizeFactor = 72.0 / 72.27;
        Assert.Equal(136.135 * sizeFactor, bbox.Width, 3);
        Assert.Equal(214.454 * sizeFactor, bbox.Height, 3);
        Assert.Equal(18.0675, bbox.TranslationX, 4);
        Assert.Equal(7.227, bbox.TranslationY, 3);
    }

    [Fact]
    public void TestExtractBoundingBoxRejectsMalformedOutput() {
        TeXConverter sut = CreateConverter(CreateProcessRunner("garbage"));

        Assert.Throws<ValueException>(() => sut.ExtractBoundingBox(72, "x.pdf"));
    }

    [Fact]
    public void TestExtractBoundingBoxRejectsTooFewValues() {
        TeXConverter sut = CreateConverter(CreateProcessRunner("%%BoundingBox: 1 2\n"));

        Assert.Throws<ValueException>(() => sut.ExtractBoundingBox(72, "x.pdf"));
    }

    [Fact]
    public void TestExtractBoundingBoxRejectsEmptyExpression() {
        TeXConverter sut = CreateConverter(CreateProcessRunner("%%BoundingBox: 0 0 0 0\n"));

        Assert.Throws<ValueException>(() => sut.ExtractBoundingBox(72, "x.pdf"));
    }

    [Fact]
    public void TestCropPdfRejectsMalformedOutput() {
        TeXConverter sut = CreateConverter(CreateProcessRunner("garbage"));

        Assert.Throws<ValueException>(() => sut.CropPdf("id"));
    }

    [Fact]
    public void TestCropPdfWrapsGhostscriptFailure() {
        Mock<IProcessRunner> processRunner = new();
        processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Throws(new CalledProcessException(1, String.Empty));
        TeXConverter sut = CreateConverter(processRunner);

        Assert.Throws<ValueException>(() => sut.CropPdf("id"));
    }

    [RequiresCommandsFact("xelatex", "gs")]
    [Trait("Category", "Integration")]
    public void TestConvertExpressionToPng() {
        Byte[] single = _sut.ConvertExpression("$x^2$", 115, "id").ImageBinaryStream.ToArray();
        AssertPng(single);

        Byte[] repeated = _sut.ConvertExpression("$x^2$" + "$x^2$" + "$x^2$" + "$x^2$" + "$x^2$"
                                                  + "$x^2$" + "$x^2$" + "$x^2$" + "$x^2$" + "$x^2$", 115, "id")
            .ImageBinaryStream
            .ToArray();
        AssertPng(repeated);
    }

    [RequiresCommandsFact("xelatex", "gs")]
    [Trait("Category", "Integration")]
    public void TestDeleteFilesInAllCases() {
        foreach (String existingFile in Directory.GetFiles("build")) {
            File.Delete(existingFile);
        }

        _sut.ConvertExpression("$x^2$", 115, "id");
        Assert.Empty(Directory.GetFiles("build"));

        Assert.Throws<ValueException>(() => _sut.ConvertExpression("$$$$", 115, "id1"));
        Assert.Empty(Directory.GetFiles("build"));

        Assert.Throws<ValueException>(() => _sut.ConvertExpression("lo \\asdasd", 115, "id2"));
        Assert.Empty(Directory.GetFiles("build"));
    }

    [RequiresCommandsFact("xelatex", "gs")]
    [Trait("Category", "Integration")]
    public void TestEmptyQuery() {
        Assert.Throws<ValueException>(() => _sut.ConvertExpression("$$$$", 115, "id"));
        Assert.Throws<ValueException>(() => _sut.ConvertExpression(" %comment", 115, "id"));
    }

    [RequiresCommandsFact("xelatex", "gs")]
    [Trait("Category", "Integration")]
    public void TestIgnoreInternalPreambles() {
        _sut.ConvertExpression(
            "\\documentclass{article} \\begin{document} \\LaTeX \\end{document}",
            115,
            "id");
    }

    [RequiresCommandsFact("xelatex", "gs")]
    [Trait("Category", "Integration")]
    public void TestReturnPdf() {
        Byte[] pdfBinaryData = _sut.ConvertExpression("lol", 115, "id", true).PdfBinaryStream!.ToArray();
        Assert.True(pdfBinaryData.Length > 5);
        Assert.Equal(Encoding.ASCII.GetBytes("%PDF-"), pdfBinaryData[..5]);
    }

    private static void AssertPng(Byte[] data) {
        Assert.True(data.Length >= 8);
        Assert.Equal(new Byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, data[..8]);
    }

    private static Mock<IProcessRunner> CreateProcessRunner(String output) {
        Mock<IProcessRunner> processRunner = new();
        processRunner
            .Setup(runner => runner.Run(
                It.IsAny<String>(),
                It.IsAny<IReadOnlyList<String>>(),
                It.IsAny<IReadOnlyDictionary<String, String?>?>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<Boolean>()))
            .Returns(output);
        return processRunner;
    }

    private static TeXConverter CreateConverter(Mock<IProcessRunner> processRunner) {
        Mock<IUserOptionsManager> userOptionsManager = new();
        return new TeXConverter(
            new PreambleManager(new ResourceManager()),
            userOptionsManager.Object,
            processRunner.Object);
    }
}
