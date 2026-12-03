using InXeLaTeXbot.Resources;

namespace InXeLaTeXbot.Tests.Resources;

public sealed class ResourceManagerTest {
    private readonly ResourceManager _sut = new();

    [Fact]
    public void TestGetString() {
        Assert.Equal("Telegram error: ", _sut.GetString("telegram_error"));
    }

    [Fact]
    public void TestMissingStringThrows() {
        Assert.Throws<KeyNotFoundException>(() => _sut.GetString("does_not_exist"));
    }

    [Fact]
    public void TestStringsAreCached() {
        String filePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        try {
            File.WriteAllText(filePath, "{\"greeting\":\"first\"}");
            ResourceManager manager = new(filePath);
            Assert.Equal("first", manager.GetString("greeting"));

            File.WriteAllText(filePath, "{\"greeting\":\"second\"}");
            Assert.Equal("first", manager.GetString("greeting"));
        } finally {
            if (File.Exists(filePath)) {
                File.Delete(filePath);
            }
        }
    }
}
