using System.Text.Json.Serialization;

using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Data;

/// <summary>
/// Per-user options. The JSON property names match the keys of the Python dictionaries
/// (<c>show_code_in_caption</c>, <c>dpi</c>). Nullable members are used so that a missing
/// key can be distinguished from a stored value.
/// </summary>
public sealed class UserOptions {
    [JsonPropertyName("show_code_in_caption")]
    public Boolean? ShowCodeInCaption { get; set; }

    [JsonPropertyName("dpi")]
    public Int64? Dpi { get; set; }

    [JsonPropertyName("engine")]
    public TeXEngine? Engine { get; set; }
}
