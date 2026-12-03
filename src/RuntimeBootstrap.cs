namespace InXeLaTeXbot;

/// <summary>
/// Replaces <c>setup.ps1</c>: ensures that the directories and the settings file required
/// by the bot exist before it starts. Existing files are never overwritten, so running the
/// bot multiple times is safe.
/// </summary>
public static class RuntimeBootstrap {
    public const String SettingsFileName = "settings.xml";

    /// <summary>
    /// Files that must be shipped with the application. They cannot be generated and a
    /// missing file means that the bot is running from the wrong directory or that the
    /// deployment is incomplete.
    /// </summary>
    public static readonly IReadOnlyList<String> RequiredResourceFiles = new[] {
        "strings.json",
        "default_preamble.txt",
        "demo.png",
        "available_commands.html",
    };

    private static readonly String[] runtimeDirectories = new[] {
        "resources",
        "build",
        "log",
    };

    public static void EnsureInitialized(String rootDirectory = ".") {
        foreach (String directory in runtimeDirectories) {
            Directory.CreateDirectory(Path.Combine(rootDirectory, directory));
        }

        String settingsPath = Path.Combine(rootDirectory, "resources", SettingsFileName);
        SettingsProvider.EnsureSettingsFile(settingsPath);
    }

    public static IReadOnlyList<String> FindMissingResourceFiles(String rootDirectory = ".") {
        return RequiredResourceFiles
            .Select(fileName => Path.Combine(rootDirectory, "resources", fileName))
            .Where(path => !File.Exists(path))
            .ToList();
    }
}
