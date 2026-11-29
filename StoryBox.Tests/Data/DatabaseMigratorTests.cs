using Dapper;
using StoryBox.Data;

namespace StoryBox.Tests.Data;

public class DatabaseMigratorTests
{
    [Fact]
    public async Task NewDatabase_IsCreatedWithLatestVersionAndWal()
    {
        await using var db = await TestDatabase.CreateMigratedAsync();

        await using var connection = await db.ConnectionFactory.OpenAsync(CancellationToken.None);
        Assert.True(File.Exists(db.Path));
        Assert.Equal(DatabaseMigrator.LatestVersion, await connection.ExecuteScalarAsync<int>("PRAGMA user_version;"));
        Assert.Equal("wal", await connection.ExecuteScalarAsync<string>("PRAGMA journal_mode;"));

        var tables = (await connection.QueryAsync<string>(
            "SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name;")).ToList();
        Assert.Equal(["Audiobook", "Button", "Card", "PlaybackState", "Setting"], tables);
    }

    [Fact]
    public async Task SecondRun_ChangesNothing()
    {
        await using var db = await TestDatabase.CreateMigratedAsync();

        await db.Migrator.MigrateAsync(CancellationToken.None);

        await using var connection = await db.ConnectionFactory.OpenAsync(CancellationToken.None);
        Assert.Equal(2, await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Button;"));
    }

    [Fact]
    public async Task NewerDatabase_IsRejected()
    {
        await using var db = await TestDatabase.CreateMigratedAsync();
        await using (var connection = await db.ConnectionFactory.OpenAsync(CancellationToken.None))
        {
            await connection.ExecuteAsync($"PRAGMA user_version = {DatabaseMigrator.LatestVersion + 1};");
        }

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.Migrator.MigrateAsync(CancellationToken.None));
        Assert.Contains("newer", ex.Message);
    }

    [Fact]
    public void LoadMigrations_SortsAndIgnoresOtherResources()
    {
        var migrations = DatabaseMigrator.LoadMigrations(
        [
            "StoryBox.Data.Migrations.002_second.sql",
            "StoryBox.Data.Other.txt",
            "StoryBox.Data.Migrations.001_initial.sql",
        ]);

        Assert.Equal([1, 2], migrations.Select(m => m.Version));
        Assert.Equal("second", migrations[1].Name);
    }

    [Theory]
    [InlineData("StoryBox.Data.Migrations.001_a.sql", "StoryBox.Data.Migrations.003_c.sql")]
    [InlineData("StoryBox.Data.Migrations.002_b.sql")]
    [InlineData("StoryBox.Data.Migrations.001_a.sql", "StoryBox.Data.Migrations.001_b.sql")]
    public void LoadMigrations_RejectsGapsAndDuplicates(params string[] names) =>
        Assert.Throws<InvalidOperationException>(() => DatabaseMigrator.LoadMigrations(names));

    [Fact]
    public void EmbeddedMigrations_ArePresent() =>
        Assert.True(DatabaseMigrator.LatestVersion >= 1);
}
