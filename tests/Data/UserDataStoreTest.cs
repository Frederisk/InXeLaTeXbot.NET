using InXeLaTeXbot.Data;
using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Tests.Data;

public sealed class UserDataStoreTest : IDisposable {
    private readonly String _directory;
    private readonly String _filePath;

    public UserDataStoreTest() {
        _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _filePath = Path.Combine(_directory, "users.xml");
    }

    [Fact]
    public void TestUpdatePersistsEveryValue() {
        UserDataStore store = new(_filePath);
        store.Update(115, record => {
            record.Preamble = "\\documentclass{article}\n\\begin{document}";
            record.Dpi = 800;
            record.ShowCodeInCaption = true;
            record.Engine = TeXEngine.LuaLaTeX;
        });

        UserDataStore reloaded = new(_filePath);
        UserRecord record = Assert.IsType<UserRecord>(reloaded.Find(115));
        Assert.Equal("\\documentclass{article}\n\\begin{document}", record.Preamble);
        Assert.Equal(800, record.Dpi);
        Assert.True(record.ShowCodeInCaption);
        Assert.Equal(TeXEngine.LuaLaTeX, record.Engine);
        Assert.Equal(new Int64[] { 115 }, reloaded.GetKnownUserIds());
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public void TestFindDoesNotCreateTheFile() {
        UserDataStore store = new(_filePath);

        Assert.Null(store.Find(115));
        Assert.False(store.Contains(115));
        Assert.False(File.Exists(_filePath));
    }

    [Fact]
    public void TestGetOrCreateCreatesRecord() {
        UserDataStore store = new(_filePath);

        UserRecord record = store.GetOrCreate(115);

        Assert.NotNull(record);
        Assert.True(store.Contains(115));
        Assert.True(File.Exists(_filePath));
    }

    [Fact]
    public void TestConcurrentUpdatesPreserveEveryUser() {
        UserDataStore store = new(_filePath);

        Parallel.For(1, 101, userId => store.Update(userId, record => record.Dpi = userId * 10));

        UserDataStore reloaded = new(_filePath);
        Assert.Equal(100, reloaded.GetKnownUserIds().Count);
        Assert.Equal(500, reloaded.Find(50)!.Dpi);
    }

    [Fact]
    public void TestPreambleSpecialCharactersRoundTrip() {
        String preamble = "\\documentclass{article}\n% <tag> & \"quoted\"\n\\begin{document}";
        UserDataStore store = new(_filePath);

        store.Update(115, record => record.Preamble = preamble);

        Assert.Equal(preamble, new UserDataStore(_filePath).Find(115)!.Preamble);
    }

    [Fact]
    public void TestCorruptFileIsBackedUpAndReplaced() {
        File.WriteAllText(_filePath, "<users><user id=\"115\">");
        UserDataStore store = new(_filePath);

        Assert.Empty(store.GetKnownUserIds());
        Assert.NotEmpty(Directory.GetFiles(_directory, "users.xml.corrupt-*"));

        store.Update(116, record => record.Dpi = 300);

        Assert.True(new UserDataStore(_filePath).Contains(116));
    }

    [Fact]
    public void TestInvalidValuesAreIgnored() {
        File.WriteAllText(
            _filePath,
            """
            <?xml version="1.0" encoding="utf-8"?>
            <users>
              <user id="not-a-number"><dpi>300</dpi></user>
              <user id="115"><dpi>abc</dpi><show_code_in_caption>maybe</show_code_in_caption></user>
            </users>
            """);
        UserDataStore store = new(_filePath);

        UserRecord record = store.Find(115)!;
        Assert.Null(record.Dpi);
        Assert.Null(record.ShowCodeInCaption);
        Assert.Single(store.GetKnownUserIds());
    }

    public void Dispose() {
        if (Directory.Exists(_directory)) {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
