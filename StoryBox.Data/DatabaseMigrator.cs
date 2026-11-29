using System.Reflection;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Extensions.Logging;

namespace StoryBox.Data;

/// <summary>
/// Applies the embedded SQL scripts <c>Migrations/NNN_name.sql</c> in order.
/// The applied version is stored in <c>PRAGMA user_version</c>.
/// </summary>
public sealed partial class DatabaseMigrator(SqliteConnectionFactory connectionFactory, ILogger<DatabaseMigrator> logger)
{
    internal sealed record Migration(int Version, string Name, string ResourceName);

    private static readonly IReadOnlyList<Migration> EmbeddedMigrations = LoadMigrations(
        typeof(DatabaseMigrator).Assembly.GetManifestResourceNames());

    public static int LatestVersion => EmbeddedMigrations.Count;

    public async Task MigrateAsync(CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(connectionFactory.DatabasePath));
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);

        // Persistent setting stored in the database file.
        await connection.ExecuteScalarAsync<string>("PRAGMA journal_mode = WAL;");

        var current = await connection.ExecuteScalarAsync<int>("PRAGMA user_version;");
        if (current > LatestVersion)
        {
            throw new InvalidOperationException(
                $"Database version {current} is newer than this software supports ({LatestVersion}). " +
                "Please install a newer version of StoryBox.");
        }

        foreach (var migration in EmbeddedMigrations.Where(m => m.Version > current))
        {
            logger.LogInformation("Applying database migration {Version}: {Name}", migration.Version, migration.Name);

            var script = ReadScript(migration.ResourceName);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await connection.ExecuteAsync(script, transaction: transaction);
            // PRAGMA does not support parameters; the version is an int from our own resource name.
            await connection.ExecuteAsync($"PRAGMA user_version = {migration.Version};", transaction: transaction);
            await transaction.CommitAsync(cancellationToken);
        }

        if (current < LatestVersion)
        {
            logger.LogInformation("Database migrated from version {From} to {To}", current, LatestVersion);
        }
    }

    /// <summary>Parses and validates resource names: versions must be unique and contiguous from 1.</summary>
    internal static IReadOnlyList<Migration> LoadMigrations(IEnumerable<string> resourceNames)
    {
        var migrations = resourceNames
            .Select(name => (Name: name, Match: MigrationResourceRegex().Match(name)))
            .Where(x => x.Match.Success)
            .Select(x => new Migration(int.Parse(x.Match.Groups["version"].Value), x.Match.Groups["name"].Value, x.Name))
            .OrderBy(m => m.Version)
            .ToList();

        for (var i = 0; i < migrations.Count; i++)
        {
            if (migrations[i].Version != i + 1)
            {
                throw new InvalidOperationException(
                    $"Migration scripts must be numbered contiguously from 001. Expected {i + 1:000}, " +
                    $"found '{migrations[i].ResourceName}'.");
            }
        }

        return migrations;
    }

    private static string ReadScript(string resourceName)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Migration resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [GeneratedRegex(@"\.Migrations\.(?<version>\d{3})_(?<name>\w+)\.sql$")]
    private static partial Regex MigrationResourceRegex();
}
