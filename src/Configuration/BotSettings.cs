using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Configuration;

/// <summary>
/// Bot-wide defaults stored in <c>resources/settings.xml</c>. Per-user values override
/// these settings.
/// </summary>
public sealed class BotSettings {
    public const Int64 DefaultDpiValue = 300;
    public const Boolean DefaultShowCodeInCaption = false;
    public const Int64 DefaultMaxPreambleLength = 4000;
    public const Int64 DefaultInlineQueryDebounceMilliseconds = 400;
    public const Int32 DefaultMaxConcurrentCompilations = 0;

    public TeXEngine DefaultEngine { get; set; } = TeXEngine.XeLaTeX;

    public Int64 DefaultDpi { get; set; } = DefaultDpiValue;

    public Boolean ShowCodeInCaptionByDefault { get; set; } = DefaultShowCodeInCaption;

    public Int64 MaxPreambleLength { get; set; } = DefaultMaxPreambleLength;

    public Int64 InlineQueryDebounceMilliseconds { get; set; } = DefaultInlineQueryDebounceMilliseconds;

    /// <summary>
    /// Maximum number of simultaneously running TeX processes. 0 means one per CPU core.
    /// </summary>
    public Int32 MaxConcurrentCompilations { get; set; } = DefaultMaxConcurrentCompilations;

    public BotSettings Clone() {
        return new BotSettings {
            DefaultEngine = this.DefaultEngine,
            DefaultDpi = this.DefaultDpi,
            ShowCodeInCaptionByDefault = this.ShowCodeInCaptionByDefault,
            MaxPreambleLength = this.MaxPreambleLength,
            InlineQueryDebounceMilliseconds = this.InlineQueryDebounceMilliseconds,
            MaxConcurrentCompilations = this.MaxConcurrentCompilations,
        };
    }
}
