using System.Text.Json;

namespace InXeLaTeXbot.Resources;

/// <summary>
/// Reads localized strings from the JSON resource file. The file is parsed once on first
/// use; changing it requires a restart.
/// </summary>
public sealed class ResourceManager : IResourceManager {
    private readonly String _stringsFile;
    private readonly Lock _lock = new();
    private Dictionary<String, String>? _strings;

    public ResourceManager(String stringsFile = "resources/strings.json") {
        _stringsFile = stringsFile;
    }

    public String GetString(String stringId) {
        Dictionary<String, String> strings;
        lock (_lock) {
            strings = _strings ??= this.LoadStrings();
        }

        if (!strings.TryGetValue(stringId, out String? value)) {
            throw new KeyNotFoundException(
                $"String resource \"{stringId}\" was not found in {_stringsFile}.");
        }

        return value;
    }

    private Dictionary<String, String> LoadStrings() {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(_stringsFile));
        Dictionary<String, String> strings = new(StringComparer.Ordinal);
        foreach (JsonProperty property in document.RootElement.EnumerateObject()) {
            strings[property.Name] = property.Value.GetString() ?? String.Empty;
        }

        return strings;
    }
}
