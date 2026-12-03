using InXeLaTeXbot.Data;

namespace InXeLaTeXbot.Tests.Data;

public sealed class UsersManagerTest : IDisposable {
    private readonly String _testFile;
    private readonly UsersManager _sut;

    public UsersManagerTest() {
        _testFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xml");
        _sut = new UsersManager(new UserDataStore(_testFile));
    }

    [Fact]
    public void TestAddUser() {
        _sut.AddUser(115);
        Assert.True(_sut.IsKnownUser(115));
        Assert.False(_sut.IsKnownUser(116));
    }

    [Fact]
    public void TestGetKnownUsers() {
        _sut.AddUser(115);
        _sut.AddUser(116);

        Assert.Equal(new Int64[] { 115, 116 }, _sut.GetKnownUsers().OrderBy(userId => userId));
    }

    public void Dispose() {
        if (File.Exists(_testFile)) {
            File.Delete(_testFile);
        }
    }
}
