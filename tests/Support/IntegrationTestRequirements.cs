using Xunit;

namespace InXeLaTeXbot.Tests.Support;

/// <summary>
/// Integration tests call the real TeX engines and Ghostscript. When a required tool is
/// missing they are skipped instead of failing, so a fresh checkout gives a predictable
/// result on machines without the full toolchain.
/// </summary>
internal static class IntegrationTestRequirements {
    /// <summary>
    /// Checks whether <paramref name="command"/> can be found in one of the PATH directories.
    /// </summary>
    public static Boolean IsCommandAvailable(String command) {
        String? path = Environment.GetEnvironmentVariable("PATH");
        if (String.IsNullOrWhiteSpace(path)) {
            return false;
        }

        String[] extensions = OperatingSystem.IsWindows()
            ? new[] { "", ".exe", ".cmd", ".bat" }
            : new[] { "" };

        foreach (String directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)) {
            foreach (String extension in extensions) {
                try {
                    if (File.Exists(Path.Combine(directory, command + extension))) {
                        return true;
                    }
                } catch (ArgumentException) {
                    // Ignore malformed PATH entries.
                }
            }
        }

        return false;
    }

    public static String GetDisplayName(String command) {
        return command switch {
            "gs" => "Ghostscript (gs)",
            "xelatex" => "XeLaTeX",
            "lualatex" => "LuaLaTeX",
            "pdflatex" => "pdfLaTeX",
            _ => command,
        };
    }
}

/// <summary>
/// A fact that requires one or more external commands. When one is missing the fact is
/// reported as skipped during discovery, which keeps the integration suite self-contained.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresCommandsFactAttribute : FactAttribute {
    public RequiresCommandsFactAttribute(params String[] commands) {
        String? missing = commands.FirstOrDefault(
            command => !IntegrationTestRequirements.IsCommandAvailable(command));
        if (missing is not null) {
            Skip = $"{IntegrationTestRequirements.GetDisplayName(missing)} is not installed or is not on PATH.";
        }
    }
}
