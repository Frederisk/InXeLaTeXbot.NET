using Moq;

namespace InXeLaTeXbot.Tests;

public sealed class LatexConverterTest {
    private readonly LatexConverter _sut;

    public LatexConverterTest() {
        Mock<IUserOptionsManager> userOptionsManager = new();
        userOptionsManager
            .Setup(manager => manager.GetDpiOption(It.IsAny<Int64>()))
            .Returns(720);
        _sut = new LatexConverter(
            new PreambleManager(new ResourceManager()),
            userOptionsManager.Object);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void TestExtractBoundingBox() {
        LoggingServer.GetInstance().Debug("Extracting bbox");
        _sut.ExtractBoundingBox(720, "resources/test/bbox.pdf");
        LoggingServer.GetInstance().Debug("Extracted bbox");
    }

    [Fact]
    public void TestCorrectBoundingBoxAspectRaito() {
        // Ported verbatim from the (empty) Python test.
    }

    [Fact]
    public void TestSafeEnvContainsPlatformEssentials() {
        Assert.Equal("p", LatexConverter.SAFE_ENV["openout_any"]);
        Assert.False(String.IsNullOrEmpty(LatexConverter.SAFE_ENV["PATH"]));
        Assert.False(String.IsNullOrEmpty(LatexConverter.SAFE_ENV["HOME"]));

        if (OperatingSystem.IsWindows()) {
            // Regression guard for the Windows-compatible SAFE_ENV: xelatex/Ghostscript need
            // SystemRoot and TEMP, which the original Python environment did not provide.
            Assert.True(LatexConverter.SAFE_ENV.ContainsKey("SystemRoot"));
            Assert.False(String.IsNullOrEmpty(LatexConverter.SAFE_ENV["TEMP"]));
            Assert.False(String.IsNullOrEmpty(LatexConverter.SAFE_ENV["OSFONTDIR"]));
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void TestPdflatex() {
        LoggingServer.GetInstance().Debug("Started pdflatex");
        _sut.Pdflatex("resources/test/pdflatex.tex");
        LoggingServer.GetInstance().Debug("Pdflatex finished");

        ValueException err = Assert.Throws<ValueException>(() => _sut.Pdflatex("resources/test/pdflatexwerror.tex"));
        Assert.Equal("! Missing lol inserted\nasldkasdaskd;laskd;a\n", err.Message);

        foreach (String file in Directory.GetFiles("build", "pdflatex*")) {
            File.Delete(file);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void TestPdflatexHangupHandling() {
        try {
            ValueException err = Assert.Throws<ValueException>(() => _sut.Pdflatex("resources/test/pdflatex_hanging_file.tex"));
            // The Python source raises "xelatex has likely hung up..." while the Python test
            // still asserted "Pdflatex has likely hung up..."; this port asserts actual behaviour.
            Assert.Equal("xelatex has likely hung up and had to be killed. Congratulations!", err.Message);
        } finally {
            foreach (String file in Directory.GetFiles("build", "pdflatex_hanging_file*")) {
                File.Delete(file);
            }
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void TestConvertExpressionToPng() {
        Byte[] binaryData = _sut.ConvertExpression("$x^2$", 115, "id").ImageBinaryStream.ToArray();
        Byte[] correctBinaryData = File.ReadAllBytes("resources/test/xsquared.png");
        Assert.InRange(binaryData.Length, correctBinaryData.Length - 50, correctBinaryData.Length + 50);

        binaryData = _sut.ConvertExpression("$x^2$" + "$x^2$" + "$x^2$" + "$x^2$" + "$x^2$"
                                             + "$x^2$" + "$x^2$" + "$x^2$" + "$x^2$" + "$x^2$", 115, "id")
            .ImageBinaryStream
            .ToArray();
        correctBinaryData = File.ReadAllBytes("resources/test/xsquared10times.png");
        Assert.InRange(binaryData.Length, correctBinaryData.Length - 50, correctBinaryData.Length + 50);
    }

    [Fact]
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

    [Fact]
    [Trait("Category", "Integration")]
    public void TestEmptyQuery() {
        Assert.Throws<ValueException>(() => _sut.ConvertExpression("$$$$", 115, "id"));
        Assert.Throws<ValueException>(() => _sut.ConvertExpression(" %comment", 115, "id"));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void TestIgnoreInternalPreambles() {
        _sut.ConvertExpression(
            "\\documentclass{article} \\begin{document} \\LaTeX \\end{document}",
            115,
            "id");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void TestReturnPdf() {
        Byte[] pdfBinaryData = _sut.ConvertExpression("lol", 115, "id", true).PdfBinaryStream!.ToArray();
        Byte[] correctBinaryData = File.ReadAllBytes("resources/test/cropped.pdf");
        Assert.InRange(pdfBinaryData.Length, correctBinaryData.Length - 50, correctBinaryData.Length + 50);
    }
}
