using Dapper;
using StoryBox.Core.Model;
using StoryBox.Core.Persistence;

namespace StoryBox.Data.Repositories;

internal sealed class CardRepository(SqliteConnectionFactory connectionFactory, TimeProvider timeProvider) : ICardRepository
{
    private const string Columns = "Id, Uid, AudiobookId, LastSeenAt";

    public async Task<Card> RegisterScanAsync(string uid, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleAsync<CardRow>(
            $"""
             INSERT INTO Card (Uid, LastSeenAt) VALUES (@Uid, @Now)
             ON CONFLICT (Uid) DO UPDATE SET LastSeenAt = excluded.LastSeenAt
             RETURNING {Columns};
             """,
            new { Uid = uid, Now = SqliteFormat.ToText(timeProvider.GetUtcNow()) });
        return row.ToModel();
    }

    public async Task<IReadOnlyList<Card>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<CardRow>($"SELECT {Columns} FROM Card ORDER BY LastSeenAt DESC, Id;");
        return [.. rows.Select(r => r.ToModel())];
    }

    public async Task<bool> AssignAsync(int cardId, int? audiobookId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(
            "UPDATE Card SET AudiobookId = @AudiobookId WHERE Id = @Id;",
            new { Id = cardId, AudiobookId = audiobookId });
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(int cardId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        return await connection.ExecuteAsync("DELETE FROM Card WHERE Id = @Id;", new { Id = cardId }) > 0;
    }

    private sealed class CardRow
    {
        public long Id { get; init; }

        public string Uid { get; init; } = string.Empty;

        public long? AudiobookId { get; init; }

        public string LastSeenAt { get; init; } = string.Empty;

        public Card ToModel() =>
            new((int)Id, Uid, (int?)AudiobookId, SqliteFormat.ToDateTimeOffset(LastSeenAt));
    }
}
