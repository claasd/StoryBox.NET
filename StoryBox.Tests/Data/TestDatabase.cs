using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StoryBox.Data;

namespace StoryBox.Tests.Data;

/// <summary>Temporary SQLite file database, deleted on dispose.</summary>
internal sealed class TestDatabase : IAsyncDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("storybox-db-").FullName;

    public TestDatabase()
    {
        Path = System.IO.Path.Combine(_directory, "sub", "storybox.db");
        ConnectionFactory = new SqliteConnectionFactory(Options.Create(new DatabaseOptions { Path = Path }));
        Migrator = new DatabaseMigrator(ConnectionFactory, NullLogger<DatabaseMigrator>.Instance);
    }

    public string Path { get; }

    public SqliteConnectionFactory ConnectionFactory { get; }

    public DatabaseMigrator Migrator { get; }

    public static async Task<TestDatabase> CreateMigratedAsync()
    {
        var database = new TestDatabase();
        await database.Migrator.MigrateAsync(CancellationToken.None);
        return database;
    }

    public ValueTask DisposeAsync()
    {
        // Pooled connections keep the file open, which prevents deletion on Windows.
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
        return ValueTask.CompletedTask;
    }
}
