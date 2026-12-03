using InXeLaTeXbot.Configuration;
using InXeLaTeXbot.Telegram;

using Telegram.Bot;

(BotConfiguration? configuration, String? configurationError) = StartupConfiguration.Load();
if (configuration is null) {
    Console.Error.WriteLine(configurationError);
    Console.Error.WriteLine(
        $"Set the {StartupConfiguration.BotTokenVariable} and {StartupConfiguration.GroupIdVariable} environment variables, then start the bot again.");
    Environment.ExitCode = 1;
    return;
}

RuntimeBootstrap.EnsureInitialized();
IReadOnlyList<String> missingResourceFiles = RuntimeBootstrap.FindMissingResourceFiles();
if (missingResourceFiles.Count > 0) {
    Console.Error.WriteLine("The following required resource files are missing:");
    foreach (String missingResourceFile in missingResourceFiles) {
        Console.Error.WriteLine("  " + missingResourceFile);
    }

    Console.Error.WriteLine("Start the bot from the repository root or redeploy the resources folder.");
    Environment.ExitCode = 1;
    return;
}

TelegramBotClient bot = new(configuration.BotToken);
TeXBot texBot = new(bot, configuration.GroupChatId);
texBot.Launch();
