using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Data;

/// <summary>
/// Per-user state stored in <c>resources/users.xml</c>. A null value means that the user
/// has not overridden the corresponding bot-wide setting.
/// </summary>
public sealed class UserRecord {
    public String? Preamble { get; set; }

    public Int64? Dpi { get; set; }

    public Boolean? ShowCodeInCaption { get; set; }

    public TeXEngine? Engine { get; set; }

    public UserRecord Clone() {
        return new UserRecord {
            Preamble = this.Preamble,
            Dpi = this.Dpi,
            ShowCodeInCaption = this.ShowCodeInCaption,
            Engine = this.Engine,
        };
    }
}
