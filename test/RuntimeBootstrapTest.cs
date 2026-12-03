namespace InXeLaTeXbot.Tests;

public sealed class RuntimeBootstrapTest : IDisposable {
    private readonly String _rootDirectory;

    public RuntimeBootstrapTest() {
        _rootDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    }

    [Fact]
    public void TestEnsureInitializedCreatesDirectoriesAndDataFiles() {
        RuntimeBootstrap.EnsureInitialized(_rootDirectory);

        Assert.True(Directory.Exists(Path.Combine(_rootDirectory, "resources")));
        Assert.True(Directory.Exists(Path.Combine(_rootDirectory, "build")));
        Assert.True(Directory.Exists(Path.Combine(_rootDirectory, "log")));
        Assert.True(File.Exists(Path.Combine(_rootDirectory, "resources", RuntimeBootstrap.SettingsFileName)));
        foreach (String fileName in RuntimeBootstrap.ResourceDatabaseFiles) {
            String path = Path.Combine(_rootDirectory, "resources", fileName);
            Assert.True(File.Exists(path));
            Assert.Equal("{}", File.ReadAllText(path));
        }
    }

    [Fact]
    public void TestEnsureInitializedDoesNotSeedLegacyFilesAfterMigration() {
        String resourcesDirectory = Path.Combine(_rootDirectory, "resources");
        Directory.CreateDirectory(resourcesDirectory);
        File.WriteAllText(
            Path.Combine(resourcesDirectory, LegacyUserDataMigrator.UsersXmlFileName),
            "<users />");

        RuntimeBootstrap.EnsureInitialized(_rootDirectory);

        foreach (String fileName in RuntimeBootstrap.ResourceDatabaseFiles) {
            Assert.False(File.Exists(Path.Combine(resourcesDirectory, fileName)));
        }
    }

    [Fact]
    public void TestEnsureInitializedDoesNotOverwriteExistingFiles() {
        String resourcesDirectory = Path.Combine(_rootDirectory, "resources");
        Directory.CreateDirectory(resourcesDirectory);
        String usersFile = Path.Combine(resourcesDirectory, "users.json");
        File.WriteAllText(usersFile, "{\"115\":{}}");

        RuntimeBootstrap.EnsureInitialized(_rootDirectory);

        Assert.Equal("{\"115\":{}}", File.ReadAllText(usersFile));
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
