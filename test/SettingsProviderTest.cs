namespace InXeLaTeXbot.Tests;

public sealed class SettingsProviderTest : IDisposable {
    private readonly String _directory;
    private readonly String _filePath;

    public SettingsProviderTest() {
        _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _filePath = Path.Combine(_directory, "settings.xml");
    }

    [Fact]
    public void TestMissingFileUsesDefaults() {
        BotSettings settings = new SettingsProvider(_filePath).Current;

        Assert.Equal(BotSettings.DefaultEngineName, settings.DefaultEngine);
        Assert.Equal(BotSettings.DefaultDpiValue, settings.DefaultDpi);
        Assert.Equal(BotSettings.DefaultShowCodeInCaption, settings.ShowCodeInCaptionByDefault);
        Assert.Equal(BotSettings.DefaultMaxPreambleLength, settings.MaxPreambleLength);
    }

    [Fact]
    public void TestReadsCustomSettings() {
        File.WriteAllText(
            _filePath,
            """
            <?xml version="1.0" encoding="utf-8"?>
            <settings>
              <default_engine>lualatex</default_engine>
              <default_dpi>600</default_dpi>
              <show_code_in_caption_by_default>true</show_code_in_caption_by_default>
              <max_preamble_length>5000</max_preamble_length>
            </settings>
            """);

        BotSettings settings = new SettingsProvider(_filePath).Current;

        Assert.Equal("lualatex", settings.DefaultEngine);
        Assert.Equal(600, settings.DefaultDpi);
        Assert.True(settings.ShowCodeInCaptionByDefault);
        Assert.Equal(5000, settings.MaxPreambleLength);
    }

    [Fact]
    public void TestMalformedFileUsesDefaults() {
        File.WriteAllText(_filePath, "<settings><default_dpi>");

        BotSettings settings = new SettingsProvider(_filePath).Current;

        Assert.Equal(BotSettings.DefaultEngineName, settings.DefaultEngine);
        Assert.Equal(BotSettings.DefaultDpiValue, settings.DefaultDpi);
    }

    [Fact]
    public void TestInvalidValuesFallBackToDefaults() {
        File.WriteAllText(
            _filePath,
            """
            <?xml version="1.0" encoding="utf-8"?>
            <settings>
              <default_engine></default_engine>
              <default_dpi>-5</default_dpi>
              <show_code_in_caption_by_default>maybe</show_code_in_caption_by_default>
              <max_preamble_length>0</max_preamble_length>
            </settings>
            """);

        BotSettings settings = new SettingsProvider(_filePath).Current;

        Assert.Equal(BotSettings.DefaultEngineName, settings.DefaultEngine);
        Assert.Equal(BotSettings.DefaultDpiValue, settings.DefaultDpi);
        Assert.Equal(BotSettings.DefaultShowCodeInCaption, settings.ShowCodeInCaptionByDefault);
        Assert.Equal(BotSettings.DefaultMaxPreambleLength, settings.MaxPreambleLength);
    }

    [Fact]
    public void TestEnsureSettingsFileCreatesDefaults() {
        SettingsProvider.EnsureSettingsFile(_filePath);

        Assert.True(File.Exists(_filePath));
        Assert.Equal(BotSettings.DefaultEngineName, new SettingsProvider(_filePath).Current.DefaultEngine);
    }

    [Fact]
    public void TestReturnedSnapshotIsIsolated() {
        SettingsProvider provider = new(_filePath);

        provider.Current.DefaultDpi = 1000;

        Assert.Equal(BotSettings.DefaultDpiValue, provider.Current.DefaultDpi);
    }

    public void Dispose() {
        if (Directory.Exists(_directory)) {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
