using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace StoryBox.Data;

/// <summary>
/// Opens configured connections. One connection per operation; pooling is done by Microsoft.Data.Sqlite.
/// Lock contention (SQLITE_BUSY) is retried by Microsoft.Data.Sqlite until the command timeout.
/// </summary>
public sealed class SqliteConnectionFactory(IOptions<DatabaseOptions> options)
{
    public string DatabasePath { get; } = options.Value.Path;

    private readonly string _connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = options.Value.Path,
        Mode = SqliteOpenMode.ReadWriteCreate,
        ForeignKeys = true,
        Pooling = true,
    }.ToString();

    public async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);

            // Per-connection setting. With WAL, NORMAL is safe against corruption on power loss;
            // at most the last transaction may be lost.
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA synchronous = NORMAL;";
            await command.ExecuteNonQueryAsync(cancellationToken);

            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
