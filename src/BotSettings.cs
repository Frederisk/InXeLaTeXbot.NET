namespace InXeLaTeXbot;

/// <summary>
/// Bot-wide defaults stored in <c>resources/settings.xml</c>. Per-user values override
/// these settings.
/// </summary>
public sealed class BotSettings {
    public const Int64 DefaultDpiValue = 300;
    public const Boolean DefaultShowCodeInCaption = false;
    public const Int64 DefaultMaxPreambleLength = 4000;

    public TeXEngine DefaultEngine { get; set; } = TeXEngine.XeLaTeX;

    public Int64 DefaultDpi { get; set; } = DefaultDpiValue;

    public Boolean ShowCodeInCaptionByDefault { get; set; } = DefaultShowCodeInCaption;

    public Int64 MaxPreambleLength { get; set; } = DefaultMaxPreambleLength;

    public BotSettings Clone() {
        return new BotSettings {
            DefaultEngine = DefaultEngine,
            DefaultDpi = DefaultDpi,
            ShowCodeInCaptionByDefault = ShowCodeInCaptionByDefault,
            MaxPreambleLength = MaxPreambleLength,
        };
    }
}
