using System.Text.Json;

namespace InXeLaTeXbot;

/// <summary>
/// Reads localized strings from the JSON resource file. Like the Python implementation,
/// the file is re-read on every access.
/// </summary>
public sealed class ResourceManager : IResourceManager {
    private readonly String _stringsFile;

    public ResourceManager(String stringsFile = "resources/strings.json") {
        _stringsFile = stringsFile;
    }

    public String GetString(String stringId) {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(_stringsFile));
        return document.RootElement.GetProperty(stringId).GetString()!;
    }
}
