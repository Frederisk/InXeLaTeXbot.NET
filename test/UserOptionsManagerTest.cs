namespace InXeLaTeXbot.Tests;

public sealed class UserOptionsManagerTest : IDisposable {
    private readonly String _testFile;
    private readonly UserOptionsManager _sut;

    public UserOptionsManagerTest() {
        _testFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(_testFile, "{\"115\":{\"show_code_in_caption\":false}}");
        _sut = new UserOptionsManager(_testFile);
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
    }

    [Fact]
    public void TestGetDpiOption() {
        Int64 dpi = _sut.GetDpiOption(115);
        Assert.Equal(300, dpi);
    }

    public void Dispose() {
        File.Delete(_testFile);
    }
}
