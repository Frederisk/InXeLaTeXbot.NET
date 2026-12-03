using System.Globalization;
using System.Xml.Linq;

using InXeLaTeXbot.Infrastructure;
using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Configuration;

/// <summary>
/// Loads the bot-wide settings once and keeps them in memory. A missing or unreadable file
/// falls back to <see cref="BotSettings"/> defaults so that the bot can still start.
/// </summary>
public sealed class SettingsProvider : ISettingsProvider {
    public const String DefaultPath = "resources/settings.xml";

    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly String _filePath;
    private readonly Lock _lock = new();
    private BotSettings? _settings;

    public SettingsProvider(String filePath = DefaultPath) {
        _filePath = filePath;
    }

    public BotSettings Current {
        get {
            lock (_lock) {
                _settings ??= Load();
                return _settings.Clone();
            }
        }
    }

    public static void EnsureSettingsFile(String filePath = DefaultPath) {
        if (File.Exists(filePath)) {
            return;
        }

        XmlFile.SaveAtomic(CreateDocument(new BotSettings()), filePath);
    }

    private BotSettings Load() {
        XDocument? document = XmlFile.TryLoad(_filePath, out String? error);
        if (error is not null) {
            logger.Warn($"Could not read {_filePath}: {error}. Using default settings.");
            return new BotSettings();
        }

        if (document?.Root is null) {
            return new BotSettings();
        }

        XElement root = document.Root;
        String? engine = root.Element("default_engine")?.Value;
        Int64? defaultDpi = TryParseInt64(root.Element("default_dpi")?.Value);
        Boolean? showCodeInCaption = TryParseBoolean(
            root.Element("show_code_in_caption_by_default")?.Value);
        Int64? maxPreambleLength = TryParseInt64(root.Element("max_preamble_length")?.Value);
        Int64? inlineQueryDebounce = TryParseInt64(root.Element("inline_query_debounce_ms")?.Value);
        Int64? maxConcurrentCompilations = TryParseInt64(root.Element("max_concurrent_compilations")?.Value);

        return new BotSettings {
            DefaultEngine = TeXEngineExtensions.TryParse(engine, out TeXEngine parsedEngine)
                ? parsedEngine
                : TeXEngine.XeLaTeX,
            DefaultDpi = defaultDpi is > 0 ? defaultDpi.Value : BotSettings.DefaultDpiValue,
            ShowCodeInCaptionByDefault = showCodeInCaption ?? BotSettings.DefaultShowCodeInCaption,
            MaxPreambleLength = maxPreambleLength is > 0
                ? maxPreambleLength.Value
                : BotSettings.DefaultMaxPreambleLength,
            InlineQueryDebounceMilliseconds = inlineQueryDebounce is >= 0
                ? inlineQueryDebounce.Value
                : BotSettings.DefaultInlineQueryDebounceMilliseconds,
            MaxConcurrentCompilations = maxConcurrentCompilations is >= 0 and <= Int32.MaxValue
                ? (Int32)maxConcurrentCompilations.Value
                : BotSettings.DefaultMaxConcurrentCompilations,
        };
    }

    private static XDocument CreateDocument(BotSettings settings) {
        return new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(
                "settings",
                new XElement("default_engine", settings.DefaultEngine.CommandName()),
                new XElement("default_dpi", settings.DefaultDpi),
                new XElement(
                    "show_code_in_caption_by_default",
                    settings.ShowCodeInCaptionByDefault ? "true" : "false"),
                new XElement("max_preamble_length", settings.MaxPreambleLength),
                new XElement("inline_query_debounce_ms", settings.InlineQueryDebounceMilliseconds),
                new XElement("max_concurrent_compilations", settings.MaxConcurrentCompilations)));
    }

    private static Int64? TryParseInt64(String? value) {
        return Int64.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out Int64 parsed)
            ? parsed
            : null;
    }

    private static Boolean? TryParseBoolean(String? value) {
        return Boolean.TryParse(value, out Boolean parsed) ? parsed : null;
    }
}
