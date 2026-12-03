using System.Globalization;
using System.Xml.Linq;

using InXeLaTeXbot.Infrastructure;
using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Data;

/// <summary>
/// Unified storage for every per-user value. Replaces the former <c>users.json</c>,
/// <c>options.json</c> and <c>preambles.json</c> files with a single readable XML
/// document. The document is loaded once and kept in memory; every update is written
/// atomically.
/// </summary>
public sealed class UserDataStore : IUserDataStore {
    public const String DefaultPath = "resources/users.xml";

    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly String _filePath;
    private readonly Lock _lock = new();
    private Dictionary<Int64, UserRecord>? _users;

    public UserDataStore(String filePath = DefaultPath) {
        _filePath = filePath;
    }

    public IReadOnlyCollection<Int64> GetKnownUserIds() {
        lock (_lock) {
            return LoadLocked().Keys.ToList();
        }
    }

    public Boolean Contains(Int64 userId) {
        lock (_lock) {
            return LoadLocked().ContainsKey(userId);
        }
    }

    public UserRecord? Find(Int64 userId) {
        lock (_lock) {
            return LoadLocked().TryGetValue(userId, out UserRecord? record) ? record.Clone() : null;
        }
    }

    public UserRecord GetOrCreate(Int64 userId) {
        lock (_lock) {
            Dictionary<Int64, UserRecord> users = LoadLocked();
            if (!users.TryGetValue(userId, out UserRecord? record)) {
                record = new UserRecord();
                users[userId] = record;
                SaveLocked(users);
            }

            return record.Clone();
        }
    }

    public void Update(Int64 userId, Action<UserRecord> update) {
        ArgumentNullException.ThrowIfNull(update);

        lock (_lock) {
            Dictionary<Int64, UserRecord> users = LoadLocked();
            if (!users.TryGetValue(userId, out UserRecord? record)) {
                record = new UserRecord();
                users[userId] = record;
            }

            update(record);
            SaveLocked(users);
        }
    }

    public void SetMany(IEnumerable<KeyValuePair<Int64, UserRecord>> records) {
        ArgumentNullException.ThrowIfNull(records);

        lock (_lock) {
            Dictionary<Int64, UserRecord> users = new();
            foreach ((Int64 userId, UserRecord record) in records) {
                users[userId] = record.Clone();
            }

            SaveLocked(users);
        }
    }

    private Dictionary<Int64, UserRecord> LoadLocked() {
        if (_users is not null) {
            return _users;
        }

        XDocument? document = XmlFile.TryLoad(_filePath, out String? error);
        if (error is not null) {
            logger.Warn($"Could not read {_filePath}: {error}");
            BackupCorruptFileLocked();
            _users = new Dictionary<Int64, UserRecord>();
            return _users;
        }

        _users = document is null
            ? new Dictionary<Int64, UserRecord>()
            : Parse(document);
        return _users;
    }

    private void BackupCorruptFileLocked() {
        try {
            String backupPath = $"{_filePath}.corrupt-{DateTime.Now:yyyyMMddHHmmss}";
            File.Move(_filePath, backupPath, overwrite: true);
            logger.Warn($"Backed up unreadable user database to {backupPath}");
        } catch (Exception err) when (err is IOException or UnauthorizedAccessException) {
            logger.Warn($"Could not back up unreadable user database {_filePath}: {err.Message}");
        }
    }

    private void SaveLocked(Dictionary<Int64, UserRecord> users) {
        XDocument document = new(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(
                "users",
                users.OrderBy(pair => pair.Key).Select(pair => CreateUserElement(pair.Key, pair.Value))));

        XmlFile.SaveAtomic(document, _filePath);
        _users = users;
    }

    private static XElement CreateUserElement(Int64 userId, UserRecord record) {
        XElement element = new("user", new XAttribute("id", userId));

        if (record.Preamble is not null) {
            element.Add(new XElement("preamble", record.Preamble));
        }

        if (record.Dpi is not null) {
            element.Add(new XElement("dpi", record.Dpi.Value));
        }

        if (record.ShowCodeInCaption is not null) {
            element.Add(new XElement(
                "show_code_in_caption",
                record.ShowCodeInCaption.Value ? "true" : "false"));
        }

        if (record.Engine is not null) {
            element.Add(new XElement("engine", record.Engine.Value.CommandName()));
        }

        return element;
    }

    private static Dictionary<Int64, UserRecord> Parse(XDocument document) {
        Dictionary<Int64, UserRecord> users = new();
        XElement? root = document.Root;
        if (root is null) {
            return users;
        }

        foreach (XElement userElement in root.Elements("user")) {
            if (!Int64.TryParse(
                    (String?)userElement.Attribute("id"),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out Int64 userId)) {
                logger.Warn("Skipping a user entry without a valid id");
                continue;
            }

            users[userId] = new UserRecord {
                Preamble = userElement.Element("preamble")?.Value,
                Dpi = TryParseInt64(userElement.Element("dpi")?.Value),
                ShowCodeInCaption = TryParseBoolean(userElement.Element("show_code_in_caption")?.Value),
                Engine = TryParseEngine(userElement.Element("engine")?.Value),
            };
        }

        return users;
    }

    private static Int64? TryParseInt64(String? value) {
        return Int64.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out Int64 parsed)
            ? parsed
            : null;
    }

    private static Boolean? TryParseBoolean(String? value) {
        return Boolean.TryParse(value, out Boolean parsed) ? parsed : null;
    }

    private static TeXEngine? TryParseEngine(String? value) {
        return TeXEngineExtensions.TryParse(value, out TeXEngine engine) ? engine : null;
    }
}
