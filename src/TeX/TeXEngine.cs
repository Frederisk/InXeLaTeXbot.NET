namespace InXeLaTeXbot.TeX;

/// <summary>
/// TeX engines supported by the bot.
/// </summary>
public enum TeXEngine {
    XeLaTeX,
    LuaLaTeX,
    PdfLaTeX,
}

public static class TeXEngineExtensions {
    public static IReadOnlyList<TeXEngine> All { get; } = new[] {
        TeXEngine.XeLaTeX,
        TeXEngine.LuaLaTeX,
        TeXEngine.PdfLaTeX,
    };

    public static String CommandName(this TeXEngine engine) {
        return engine switch {
            TeXEngine.XeLaTeX => "xelatex",
            TeXEngine.LuaLaTeX => "lualatex",
            TeXEngine.PdfLaTeX => "pdflatex",
            _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, null),
        };
    }

    public static String DisplayName(this TeXEngine engine) {
        return engine switch {
            TeXEngine.XeLaTeX => "XeLaTeX",
            TeXEngine.LuaLaTeX => "LuaLaTeX",
            TeXEngine.PdfLaTeX => "pdfLaTeX",
            _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, null),
        };
    }

    /// <summary>
    /// Argument that stops the engine from writing a PDF during preamble validation.
    /// XeTeX uses no-PDF mode, while pdfTeX and LuaTeX use draft mode.
    /// </summary>
    public static String NoOutputArgument(this TeXEngine engine) {
        return engine switch {
            TeXEngine.XeLaTeX => "-no-pdf",
            TeXEngine.LuaLaTeX => "--draftmode",
            TeXEngine.PdfLaTeX => "-draftmode",
            _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, null),
        };
    }

    public static Boolean TryParse(String? value, out TeXEngine engine) {
        switch (value?.Trim().ToLowerInvariant()) {
            case "xelatex":
                engine = TeXEngine.XeLaTeX;
                return true;
            case "lualatex":
                engine = TeXEngine.LuaLaTeX;
                return true;
            case "pdflatex":
                engine = TeXEngine.PdfLaTeX;
                return true;
            default:
                engine = TeXEngine.XeLaTeX;
                return false;
        }
    }
}
