using System.Text.Json;

namespace InXeLaTeXbot.Tests;

/// <summary>
/// Ensures that the JSON files produced by <c>tools/convert_pkl_to_json.py</c> can be
/// consumed by the C# models (integer dictionary keys, typed options, string preambles).
/// Empty seed files (<c>{}</c>) are ignored so the tests also run on a fresh clone.
/// </summary>
public sealed class MigratedDataTest {
    [Fact]
    public void TestConvertedOptionsAreReadable() {
        Dictionary<Int64, UserOptions>? options = Read<Dictionary<Int64, UserOptions>>("resources/options.json");
        if (options is null) {
            return;
        }

        Assert.All(options.Values, option => {
            Assert.True(option.ShowCodeInCaption.HasValue);
            Assert.True(option.Dpi.HasValue);
        });
    }

    [Fact]
    public void TestConvertedPreamblesAreReadable() {
        Dictionary<Int64, String>? preambles = Read<Dictionary<Int64, String>>("resources/preambles.json");
        if (preambles is null) {
            return;
        }

        Assert.All(preambles.Values, Assert.NotNull);
    }

    [Fact]
    public void TestConvertedUsersAreReadable() {
        Dictionary<Int64, Dictionary<String, Object?>>? users =
            Read<Dictionary<Int64, Dictionary<String, Object?>>>("resources/users.json");
        if (users is null) {
            return;
        }

        Assert.All(users.Values, Assert.NotNull);
        Assert.All(users.Keys, userId => Assert.True(userId > 0));
    }

    private static T? Read<T>(String path)
        where T : class {
        if (!File.Exists(path)) {
            return null;
        }

        String json = File.ReadAllText(path);
        return json.Trim() is "{}" ? null : JsonSerializer.Deserialize<T>(json);
    }
}
