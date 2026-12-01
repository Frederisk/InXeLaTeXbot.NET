using System.Runtime.CompilerServices;

using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace InXeLaTeXbot.Tests;

/// <summary>
/// The Python test suite was executed from the repository root and used relative paths
/// (<c>resources/...</c>, <c>build/...</c>). xUnit normally runs with the working directory
/// set to the test output folder, so this initializer restores the Python behaviour.
/// </summary>
internal static class TestEnvironment {
    [ModuleInitializer]
    internal static void Initialize() {
        Directory.SetCurrentDirectory(FindRepositoryRoot());
        Directory.CreateDirectory("build");
        EnsureResourceDatabases();
    }

    /// <summary>
    /// The runtime JSON databases contain user data and are not committed. Create empty
    /// seeds when they are absent so the tests can run on a fresh clone.
    /// </summary>
    internal static void EnsureResourceDatabases() {
        Directory.CreateDirectory("resources");
        foreach (String name in new[] { "options", "preambles", "users" }) {
            String path = Path.Combine("resources", name + ".json");
            if (!File.Exists(path)) {
                File.WriteAllText(path, "{}");
            }
        }
    }

    internal static Update CreateMessageUpdate(Int64 userId, String text, Int32 messageId = 1) {
        return new Update {
            Message = new Message {
                Id = messageId,
                From = new User { Id = userId },
                Chat = new Chat { Id = userId, Type = ChatType.Private },
                Text = text,
            },
        };
    }

    private static String FindRepositoryRoot() {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null) {
            if (File.Exists(Path.Combine(directory.FullName, "InXeLaTeXbot.slnx"))
                || File.Exists(Path.Combine(directory.FullName, "InXeLaTeXbot.sln"))) {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the solution root.");
    }
}
