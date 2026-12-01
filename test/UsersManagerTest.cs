namespace InXeLaTeXbot.Tests;

public sealed class UsersManagerTest : IDisposable {
    private readonly String _testFile;
    private readonly UsersManager _sut;

    public UsersManagerTest() {
        _testFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        // The Python test seeded the pickle with an empty-string key; JSON object keys are
        // read as integers here, so an empty object is the equivalent starting point.
        File.WriteAllText(_testFile, "{}");
        _sut = new UsersManager(_testFile);
    }

    [Fact]
    public void Test() {
        _sut.SetUser(115, new Dictionary<String, Object?>());
        Assert.Empty(_sut.GetUser(115));
    }

    [Fact]
    public void TestGetKnownUsers() {
        _sut.SetUser(115, new Dictionary<String, Object?>());
        Assert.Contains(115L, _sut.GetKnownUsers());
    }

    public void Dispose() {
        File.Delete(_testFile);
    }
}
