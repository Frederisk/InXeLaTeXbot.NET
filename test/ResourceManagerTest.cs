namespace InXeLaTeXbot.Tests;

public sealed class ResourceManagerTest {
    private readonly ResourceManager _sut = new();

    [Fact]
    public void TestGetString() {
        Assert.Equal("Telegram error: ", _sut.GetString("telegram_error"));
    }
}
