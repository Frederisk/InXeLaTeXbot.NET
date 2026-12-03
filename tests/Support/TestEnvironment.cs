using System.Runtime.CompilerServices;

using InXeLaTeXbot.Configuration;

using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace InXeLaTeXbot.Tests.Support;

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
        EnsureRuntimeResources();
    }

    /// <summary>
    /// Makes sure that the runtime directories and the settings file exist.
    /// </summary>
    internal static void EnsureRuntimeResources() {
        RuntimeBootstrap.EnsureInitialized();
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
