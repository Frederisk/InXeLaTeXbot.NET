using System.Text.Json;

namespace InXeLaTeXbot;

/// <summary>
/// One-time import of the three legacy JSON databases into <c>resources/users.xml</c>.
/// The legacy files are renamed to <c>*.migrated</c> after a successful import so that
/// the active resource directory only contains the unified database.
/// </summary>
public static class LegacyUserDataMigrator {
    public const String UsersXmlFileName = "users.xml";

    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private static readonly String[] legacyFileNames = new[] {
        "users.json",
        "options.json",
        "preambles.json",
    };

    /// <summary>
    /// Creates the unified database when it does not exist yet. Returns <c>true</c> when
    /// a migration was performed.
    /// </summary>
    public static Boolean MigrateIfNeeded(String rootDirectory = ".") {
        String resourcesDirectory = Path.Combine(rootDirectory, "resources");
        String usersXmlPath = Path.Combine(resourcesDirectory, UsersXmlFileName);
        if (File.Exists(usersXmlPath)) {
            return false;
        }

        Dictionary<Int64, UserRecord> records = new();
        ReadUsers(Path.Combine(resourcesDirectory, "users.json"), records);
        ReadOptions(Path.Combine(resourcesDirectory, "options.json"), records);
        ReadPreambles(Path.Combine(resourcesDirectory, "preambles.json"), records);

        UserDataStore store = new(usersXmlPath);
        store.SetMany(records);
        logger.Debug($"Created {usersXmlPath} with {records.Count} user(s) from the legacy databases");

        foreach (String fileName in legacyFileNames) {
            String path = Path.Combine(resourcesDirectory, fileName);
            if (!File.Exists(path)) {
                continue;
            }

            try {
                File.Move(path, path + ".migrated", overwrite: true);
            } catch (Exception err) when (err is IOException or UnauthorizedAccessException) {
                logger.Warn($"Could not rename the migrated legacy database {path}: {err.Message}");
            }
        }

        return true;
    }

    private static void ReadUsers(String path, Dictionary<Int64, UserRecord> records) {
        Dictionary<Int64, Dictionary<String, Object?>>? users =
            ReadJson<Dictionary<Int64, Dictionary<String, Object?>>>(path);
        if (users is null) {
            return;
        }

        foreach (Int64 userId in users.Keys) {
            GetOrAddRecord(records, userId);
        }
    }

    private static void ReadOptions(String path, Dictionary<Int64, UserRecord> records) {
        Dictionary<Int64, UserOptions>? options = ReadJson<Dictionary<Int64, UserOptions>>(path);
        if (options is null) {
            return;
        }

        foreach ((Int64 userId, UserOptions option) in options) {
            UserRecord record = GetOrAddRecord(records, userId);
            record.Dpi = option.Dpi;
            record.ShowCodeInCaption = option.ShowCodeInCaption;
        }
    }

    private static void ReadPreambles(String path, Dictionary<Int64, UserRecord> records) {
        Dictionary<Int64, String>? preambles = ReadJson<Dictionary<Int64, String>>(path);
        if (preambles is null) {
            return;
        }

        foreach ((Int64 userId, String preamble) in preambles) {
            GetOrAddRecord(records, userId).Preamble = preamble;
        }
    }

    private static UserRecord GetOrAddRecord(Dictionary<Int64, UserRecord> records, Int64 userId) {
        if (!records.TryGetValue(userId, out UserRecord? record)) {
            record = new UserRecord();
            records[userId] = record;
        }

        return record;
    }

    private static T? ReadJson<T>(String path)
        where T : class {
        if (!File.Exists(path)) {
            return null;
        }

        try {
            String json = File.ReadAllText(path);
            if (String.IsNullOrWhiteSpace(json) || json.Trim() is "{}" or "[]") {
                return null;
            }

            return JsonSerializer.Deserialize<T>(json);
        } catch (Exception err) when (err is JsonException or IOException or UnauthorizedAccessException) {
            logger.Warn($"Skipping unreadable legacy database {path}: {err.Message}");
            return null;
        }
    }
}
