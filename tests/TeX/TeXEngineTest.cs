using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Tests.TeX;

public sealed class TeXEngineTest {
    [Theory]
    [InlineData("xelatex", TeXEngine.XeLaTeX)]
    [InlineData("LuaLaTeX", TeXEngine.LuaLaTeX)]
    [InlineData(" pdflatex ", TeXEngine.PdfLaTeX)]
    public void TestTryParse(String value, TeXEngine expected) {
        Assert.True(TeXEngineExtensions.TryParse(value, out TeXEngine engine));
        Assert.Equal(expected, engine);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("latex")]
    public void TestTryParseRejectsUnknown(String? value) {
        Assert.False(TeXEngineExtensions.TryParse(value, out TeXEngine engine));
        Assert.Equal(TeXEngine.XeLaTeX, engine);
    }

    [Theory]
    [InlineData(TeXEngine.XeLaTeX, "xelatex", "XeLaTeX", "-no-pdf")]
    [InlineData(TeXEngine.LuaLaTeX, "lualatex", "LuaLaTeX", "--draftmode")]
    [InlineData(TeXEngine.PdfLaTeX, "pdflatex", "pdfLaTeX", "-draftmode")]
    public void TestNamesAndValidationArgument(
        TeXEngine engine,
        String commandName,
        String displayName,
        String noOutputArgument) {
        Assert.Equal(commandName, engine.CommandName());
        Assert.Equal(displayName, engine.DisplayName());
        Assert.Equal(noOutputArgument, engine.NoOutputArgument());
    }
}
