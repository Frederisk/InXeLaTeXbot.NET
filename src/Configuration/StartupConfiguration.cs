using System.Globalization;

namespace InXeLaTeXbot.Configuration;

/// <summary>
/// Immutable settings that the bot needs in order to start.
/// </summary>
public sealed record BotConfiguration(String BotToken, Int64 GroupChatId);

/// <summary>
/// Reads and validates the environment variables required by the bot. Extracted from the
/// top-level program so that every failure path can be unit tested without touching the
/// process environment.
/// </summary>
public static class StartupConfiguration {
    public const String BotTokenVariable = "BOT_TOKEN";
    public const String GroupIdVariable = "GROUP_ID";

    public static (BotConfiguration? Configuration, String? Error) Load(
        Func<String, String?>? getEnvironmentVariable = null) {
        getEnvironmentVariable ??= Environment.GetEnvironmentVariable;

        String? botToken = getEnvironmentVariable(BotTokenVariable);
        if (String.IsNullOrWhiteSpace(botToken)) {
            return (null, $"{BotTokenVariable} environment variable is not set.");
        }

        if (!botToken.Contains(':')) {
            return (null, $"{BotTokenVariable} is not a valid Telegram bot token (expected the form \"123456:ABC-DEF...\").");
        }

        String? groupId = getEnvironmentVariable(GroupIdVariable);
        if (String.IsNullOrWhiteSpace(groupId)) {
            return (null, $"{GroupIdVariable} environment variable is not set.");
        }

        if (!Int64.TryParse(groupId, NumberStyles.Integer, CultureInfo.InvariantCulture, out Int64 groupChatId)) {
            return (null, $"{GroupIdVariable} must be an integer chat id, but was \"{groupId}\".");
        }

        if (groupChatId == 0) {
            return (null, $"{GroupIdVariable} must not be 0.");
        }

        return (new BotConfiguration(botToken, groupChatId), null);
    }
}
