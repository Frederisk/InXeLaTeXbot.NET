using InXeLaTeXbot.Configuration;

namespace InXeLaTeXbot.Tests.Configuration;

public sealed class StartupConfigurationTest {
    [Fact]
    public void TestLoadReturnsConfiguration() {
        (BotConfiguration? configuration, String? error) = StartupConfiguration.Load(
            CreateEnvironment(new Dictionary<String, String?> {
                [StartupConfiguration.BotTokenVariable] = "123456:ABC-DEF",
                [StartupConfiguration.GroupIdVariable] = "-1001234567890",
            }));

        Assert.Null(error);
        Assert.NotNull(configuration);
        Assert.Equal("123456:ABC-DEF", configuration!.BotToken);
        Assert.Equal(-1001234567890, configuration.GroupChatId);
    }

    [Fact]
    public void TestMissingBotToken() {
        (BotConfiguration? configuration, String? error) = StartupConfiguration.Load(
            CreateEnvironment(new Dictionary<String, String?> {
                [StartupConfiguration.GroupIdVariable] = "-1001234567890",
            }));

        Assert.Null(configuration);
        Assert.Contains(StartupConfiguration.BotTokenVariable, error);
    }

    [Fact]
    public void TestMalformedBotToken() {
        (BotConfiguration? configuration, String? error) = StartupConfiguration.Load(
            CreateEnvironment(new Dictionary<String, String?> {
                [StartupConfiguration.BotTokenVariable] = "not-a-token",
                [StartupConfiguration.GroupIdVariable] = "-1001234567890",
            }));

        Assert.Null(configuration);
        Assert.Contains("not a valid Telegram bot token", error);
    }

    [Fact]
    public void TestMissingGroupId() {
        (BotConfiguration? configuration, String? error) = StartupConfiguration.Load(
            CreateEnvironment(new Dictionary<String, String?> {
                [StartupConfiguration.BotTokenVariable] = "123456:ABC-DEF",
            }));

        Assert.Null(configuration);
        Assert.Contains(StartupConfiguration.GroupIdVariable, error);
    }

    [Fact]
    public void TestInvalidGroupId() {
        (BotConfiguration? configuration, String? error) = StartupConfiguration.Load(
            CreateEnvironment(new Dictionary<String, String?> {
                [StartupConfiguration.BotTokenVariable] = "123456:ABC-DEF",
                [StartupConfiguration.GroupIdVariable] = "not-a-number",
            }));

        Assert.Null(configuration);
        Assert.Contains(StartupConfiguration.GroupIdVariable, error);
    }

    [Fact]
    public void TestZeroGroupId() {
        (BotConfiguration? configuration, String? error) = StartupConfiguration.Load(
            CreateEnvironment(new Dictionary<String, String?> {
                [StartupConfiguration.BotTokenVariable] = "123456:ABC-DEF",
                [StartupConfiguration.GroupIdVariable] = "0",
            }));

        Assert.Null(configuration);
        Assert.Contains(StartupConfiguration.GroupIdVariable, error);
    }

    private static Func<String, String?> CreateEnvironment(Dictionary<String, String?> values) {
        return name => values.GetValueOrDefault(name);
    }
}
