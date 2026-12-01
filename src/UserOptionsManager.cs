using System.Text.Json;

namespace InXeLaTeXbot;

/// <summary>
/// Stores per-user options. The Python implementation used a pickled dictionary; the C#
/// port stores the same logical structure as JSON.
/// </summary>
public sealed class UserOptionsManager : IUserOptionsManager {
    private readonly String _optionsFile;
    private readonly Lock _lock = new();

    public UserOptionsManager(String optionsFile = "./resources/options.json") {
        _optionsFile = optionsFile;
    }

    public Int64 GetDpiOption(Int64 userId) {
        UserOptions userOptions;
        try {
            userOptions = GetUserOptions(userId);
        } catch (KeyNotFoundException) {
            userOptions = GetDefaultUserOptions();
        }

        return userOptions.Dpi ?? GetDefaultUserOptions().Dpi!.Value;
    }

    public void SetDpiOption(Int64 userId, Int64 value) {
        UserOptions userOptions;
        try {
            userOptions = GetUserOptions(userId);
        } catch (KeyNotFoundException) {
            userOptions = GetDefaultUserOptions();
        }

        userOptions.Dpi = value;
        SetUserOptions(userId, userOptions);
    }

    public Boolean GetCodeInCaptionOption(Int64 userId) {
        UserOptions userOptions;
        try {
            userOptions = GetUserOptions(userId);
        } catch (KeyNotFoundException) {
            userOptions = GetDefaultUserOptions();
        }

        // Python raised KeyError when the key was absent; InvalidOperationException keeps that distinction.
        return userOptions.ShowCodeInCaption!.Value;
    }

    public void SetCodeInCaptionOption(Int64 userId, Boolean value) {
        UserOptions userOptions;
        try {
            userOptions = GetUserOptions(userId);
        } catch (KeyNotFoundException) {
            userOptions = GetDefaultUserOptions();
        }

        userOptions.ShowCodeInCaption = value;
        SetUserOptions(userId, userOptions);
    }

    public UserOptions GetUserOptions(Int64 userId) {
        lock (_lock) {
            Dictionary<Int64, UserOptions> userOptions = ReadOptions();
            return userOptions[userId];
        }
    }

    public void SetUserOptions(Int64 userId, UserOptions userOptions) {
        lock (_lock) {
            Dictionary<Int64, UserOptions> options = ReadOptions();
            options[userId] = userOptions;
            WriteOptions(options);
        }
    }

    public UserOptions GetDefaultUserOptions() {
        return new UserOptions { ShowCodeInCaption = false, Dpi = 300 };
    }

    private Dictionary<Int64, UserOptions> ReadOptions() {
        String json = File.ReadAllText(_optionsFile);
        return JsonSerializer.Deserialize<Dictionary<Int64, UserOptions>>(json)
               ?? new Dictionary<Int64, UserOptions>();
    }

    private void WriteOptions(Dictionary<Int64, UserOptions> options) {
        File.WriteAllText(_optionsFile, JsonSerializer.Serialize(options));
    }
}
