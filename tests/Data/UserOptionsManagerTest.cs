using InXeLaTeXbot.Configuration;
using InXeLaTeXbot.Data;
using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Tests.Data;

public sealed class UserOptionsManagerTest : IDisposable {
    private readonly String _testFile;
    private readonly UserDataStore _userDataStore;
    private readonly FixedSettingsProvider _settingsProvider = new();
    private readonly UserOptionsManager _sut;

    public UserOptionsManagerTest() {
        _testFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xml");
        _userDataStore = new UserDataStore(_testFile);
        _sut = new UserOptionsManager(_userDataStore, _settingsProvider);
    }

    [Fact]
    public void Test() {
        _sut.SetUserOptions(115, _sut.GetDefaultUserOptions());
        UserOptions options = _sut.GetUserOptions(115);
        Assert.False(options.ShowCodeInCaption);
        Assert.Equal(300, options.Dpi);
    }

    [Fact]
    public void TestSetCodeInCaption() {
        _sut.SetCodeInCaptionOption(116, true);
        Assert.True(_sut.GetUserOptions(116).ShowCodeInCaption);
        Assert.True(_sut.GetCodeInCaptionOption(116));
    }

    [Fact]
    public void TestGetDpiOption() {
        Assert.Equal(300, _sut.GetDpiOption(115));

        _sut.SetDpiOption(115, 800);
        Assert.Equal(800, _sut.GetDpiOption(115));
    }

    [Fact]
    public void TestEngineOption() {
        Assert.Equal(TeXEngine.XeLaTeX, _sut.GetEngineOption(115));

        _sut.SetEngineOption(115, TeXEngine.LuaLaTeX);
        Assert.Equal(TeXEngine.LuaLaTeX, _sut.GetEngineOption(115));

        _sut.SetEngineOption(115, null);
        Assert.Equal(TeXEngine.XeLaTeX, _sut.GetEngineOption(115));
    }

    [Fact]
    public void TestMissingOptionFallsBackToSettings() {
        _userDataStore.Update(117, record => record.Dpi = 500);

        Assert.Equal(500, _sut.GetDpiOption(117));
        Assert.False(_sut.GetCodeInCaptionOption(117));
    }

    [Fact]
    public void TestCustomSettingsAreUsedAsDefaults() {
        FixedSettingsProvider settingsProvider = new() {
            Current = new BotSettings {
                DefaultDpi = 600,
                ShowCodeInCaptionByDefault = true,
                DefaultEngine = TeXEngine.PdfLaTeX,
            },
        };
        String filePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xml");
        UserOptionsManager sut = new(new UserDataStore(filePath), settingsProvider);

        Assert.Equal(600, sut.GetDpiOption(999));
        Assert.True(sut.GetCodeInCaptionOption(999));
        Assert.Equal(TeXEngine.PdfLaTeX, sut.GetEngineOption(999));
        Assert.Equal(600, sut.GetDefaultUserOptions().Dpi);
    }

    public void Dispose() {
        if (File.Exists(_testFile)) {
            File.Delete(_testFile);
        }
    }

    private sealed class FixedSettingsProvider : ISettingsProvider {
        public BotSettings Current { get; set; } = new();
    }
}
