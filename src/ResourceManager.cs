using System.Text.Json;

namespace InXeLaTeXbot;

/// <summary>
/// Reads localized strings and numeric settings from the JSON resource files.
/// Like the Python implementation, the files are re-read on every access.
/// </summary>
public sealed class ResourceManager : IResourceManager {
    private readonly String _stringsFile;
    private readonly String _numbersFile;

    public ResourceManager(String stringsFile = "resources/strings.json", String numbersFile = "resources/numbers.json") {
        _stringsFile = stringsFile;
        _numbersFile = numbersFile;
    }

    public String GetString(String stringId) {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(_stringsFile));
        return document.RootElement.GetProperty(stringId).GetString()!;
    }

    public Int64 GetNumber(String numberId) {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(_numbersFile));
        return document.RootElement.GetProperty(numberId).GetInt64();
    }
}
