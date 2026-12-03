using InXeLaTeXbot.Configuration;

namespace InXeLaTeXbot.Tests.Configuration;

public sealed class RuntimeBootstrapTest : IDisposable {
    private readonly String _rootDirectory;

    public RuntimeBootstrapTest() {
        _rootDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    }

    [Fact]
    public void TestEnsureInitializedCreatesDirectoriesAndSettings() {
        RuntimeBootstrap.EnsureInitialized(_rootDirectory);

        Assert.True(Directory.Exists(Path.Combine(_rootDirectory, "resources")));
        Assert.True(Directory.Exists(Path.Combine(_rootDirectory, "build")));
        Assert.True(Directory.Exists(Path.Combine(_rootDirectory, "log")));
        Assert.True(File.Exists(Path.Combine(_rootDirectory, "resources", RuntimeBootstrap.SettingsFileName)));
    }

    [Fact]
    public void TestEnsureInitializedDoesNotCreateLegacyDatabases() {
        RuntimeBootstrap.EnsureInitialized(_rootDirectory);

        String resourcesDirectory = Path.Combine(_rootDirectory, "resources");
        Assert.False(File.Exists(Path.Combine(resourcesDirectory, "users.json")));
        Assert.False(File.Exists(Path.Combine(resourcesDirectory, "options.json")));
        Assert.False(File.Exists(Path.Combine(resourcesDirectory, "preambles.json")));
    }

    [Fact]
    public void TestEnsureInitializedDoesNotOverwriteSettings() {
        String resourcesDirectory = Path.Combine(_rootDirectory, "resources");
        Directory.CreateDirectory(resourcesDirectory);
        String settingsFile = Path.Combine(resourcesDirectory, RuntimeBootstrap.SettingsFileName);
        File.WriteAllText(settingsFile, "<settings><default_dpi>555</default_dpi></settings>");

        RuntimeBootstrap.EnsureInitialized(_rootDirectory);

        Assert.Equal("<settings><default_dpi>555</default_dpi></settings>", File.ReadAllText(settingsFile));
    }

    [Fact]
    public void TestFindMissingResourceFiles() {
        RuntimeBootstrap.EnsureInitialized(_rootDirectory);
        Assert.Equal(
            RuntimeBootstrap.RequiredResourceFiles.Count,
            RuntimeBootstrap.FindMissingResourceFiles(_rootDirectory).Count);

        String stringsFile = Path.Combine(_rootDirectory, "resources", "strings.json");
        File.WriteAllText(stringsFile, "{}");

        IReadOnlyList<String> missingFiles = RuntimeBootstrap.FindMissingResourceFiles(_rootDirectory);
        Assert.DoesNotContain(stringsFile, missingFiles);
        Assert.Equal(RuntimeBootstrap.RequiredResourceFiles.Count - 1, missingFiles.Count);
    }

    public void Dispose() {
        if (Directory.Exists(_rootDirectory)) {
            Directory.Delete(_rootDirectory, recursive: true);
        }
    }
}
