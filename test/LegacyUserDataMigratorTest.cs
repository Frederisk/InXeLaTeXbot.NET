namespace InXeLaTeXbot.Tests;

public sealed class LegacyUserDataMigratorTest : IDisposable {
    private readonly String _rootDirectory;
    private readonly String _resourcesDirectory;

    public LegacyUserDataMigratorTest() {
        _rootDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        _resourcesDirectory = Path.Combine(_rootDirectory, "resources");
        Directory.CreateDirectory(_resourcesDirectory);
    }

    [Fact]
    public void TestMigratesAllLegacyDatabases() {
        File.WriteAllText(Path.Combine(_resourcesDirectory, "users.json"), "{\"1\":{},\"2\":{},\"3\":{}}");
        File.WriteAllText(
            Path.Combine(_resourcesDirectory, "options.json"),
            "{\"2\":{\"show_code_in_caption\":true,\"dpi\":800}}");
        File.WriteAllText(
            Path.Combine(_resourcesDirectory, "preambles.json"),
            "{\"3\":\"\\\\documentclass{article}\"}");

        Assert.True(LegacyUserDataMigrator.MigrateIfNeeded(_rootDirectory));

        UserDataStore store = new(Path.Combine(_resourcesDirectory, "users.xml"));
        Assert.Equal(new Int64[] { 1, 2, 3 }, store.GetKnownUserIds().OrderBy(userId => userId));
        Assert.True(store.Find(2)!.ShowCodeInCaption);
        Assert.Equal(800, store.Find(2)!.Dpi);
        Assert.Equal("\\documentclass{article}", store.Find(3)!.Preamble);
        Assert.True(File.Exists(Path.Combine(_resourcesDirectory, "users.json.migrated")));
        Assert.True(File.Exists(Path.Combine(_resourcesDirectory, "options.json.migrated")));
        Assert.True(File.Exists(Path.Combine(_resourcesDirectory, "preambles.json.migrated")));
    }

    [Fact]
    public void TestSecondRunIsNoOp() {
        File.WriteAllText(Path.Combine(_resourcesDirectory, "users.json"), "{\"1\":{}}");

        Assert.True(LegacyUserDataMigrator.MigrateIfNeeded(_rootDirectory));
        Assert.False(LegacyUserDataMigrator.MigrateIfNeeded(_rootDirectory));
    }

    [Fact]
    public void TestUnreadableLegacyDatabaseIsSkipped() {
        File.WriteAllText(Path.Combine(_resourcesDirectory, "users.json"), "not json");
        File.WriteAllText(Path.Combine(_resourcesDirectory, "options.json"), "{\"2\":{\"dpi\":500}}");

        Assert.True(LegacyUserDataMigrator.MigrateIfNeeded(_rootDirectory));

        UserDataStore store = new(Path.Combine(_resourcesDirectory, "users.xml"));
        Assert.Equal(new Int64[] { 2 }, store.GetKnownUserIds());
        Assert.Equal(500, store.Find(2)!.Dpi);
    }

    [Fact]
    public void TestEmptyLegacyDatabasesProduceEmptyStore() {
        File.WriteAllText(Path.Combine(_resourcesDirectory, "users.json"), "{}");

        Assert.True(LegacyUserDataMigrator.MigrateIfNeeded(_rootDirectory));

        Assert.Empty(new UserDataStore(Path.Combine(_resourcesDirectory, "users.xml")).GetKnownUserIds());
    }

    public void Dispose() {
        if (Directory.Exists(_rootDirectory)) {
            Directory.Delete(_rootDirectory, recursive: true);
        }
    }
}
