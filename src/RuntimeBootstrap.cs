namespace InXeLaTeXbot;

/// <summary>
/// Replaces <c>setup.ps1</c>: ensures that the directories and runtime data files required
/// by the bot exist before it starts. Existing files are never overwritten, so running the
/// bot multiple times is safe.
/// </summary>
public static class RuntimeBootstrap {
    public const String SettingsFileName = "settings.xml";

    /// <summary>
    /// Files that only contain data written by the bot. They are git-ignored and are
    /// created with an empty JSON object when they are missing. They are only seeded while
    /// the unified <c>users.xml</c> database does not exist, because the legacy files are
    /// imported once by <see cref="LegacyUserDataMigrator"/>.
    /// </summary>
    public static readonly IReadOnlyList<String> ResourceDatabaseFiles = new[] {
        "options.json",
        "preambles.json",
        "users.json",
    };

    /// <summary>
    /// Files that must be shipped with the application. They cannot be generated and a
    /// missing file means that the bot is running from the wrong directory or that the
    /// deployment is incomplete.
    /// </summary>
    public static readonly IReadOnlyList<String> RequiredResourceFiles = new[] {
        "strings.json",
        "numbers.json",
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

        String usersXmlPath = Path.Combine(rootDirectory, "resources", LegacyUserDataMigrator.UsersXmlFileName);
        if (!File.Exists(usersXmlPath)) {
            foreach (String fileName in ResourceDatabaseFiles) {
                String path = Path.Combine(rootDirectory, "resources", fileName);
                if (!File.Exists(path)) {
                    File.WriteAllText(path, "{}");
                }
            }
        }

        SettingsProvider.EnsureSettingsFile(Path.Combine(rootDirectory, "resources", SettingsFileName));
    }

    public static IReadOnlyList<String> FindMissingResourceFiles(String rootDirectory = ".") {
        return RequiredResourceFiles
            .Select(fileName => Path.Combine(rootDirectory, "resources", fileName))
            .Where(path => !File.Exists(path))
            .ToList();
    }
}
