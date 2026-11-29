using Dapper;
using StoryBox.Core.Persistence;

namespace StoryBox.Data.Repositories;

internal sealed class SettingsStore(SqliteConnectionFactory connectionFactory) : ISettingsStore
{
    public async Task<IReadOnlyDictionary<string, string>> LoadAllAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<(string Key, string Value)>("SELECT Key, Value FROM Setting;");
        return rows.ToDictionary(r => r.Key, r => r.Value, StringComparer.Ordinal);
    }

    public async Task SaveAsync(IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken)
    {
        if (values.Count == 0)
        {
            return;
        }

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(
            """
            INSERT INTO Setting (Key, Value) VALUES (@Key, @Value)
            ON CONFLICT (Key) DO UPDATE SET Value = excluded.Value;
            """,
            values.Select(kv => new { kv.Key, kv.Value }),
            transaction);
        await transaction.CommitAsync(cancellationToken);
    }
}
