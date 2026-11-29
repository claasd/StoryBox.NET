using Dapper;
using StoryBox.Core.Model;
using StoryBox.Core.Persistence;

namespace StoryBox.Data.Repositories;

internal sealed class PlaybackStateRepository(SqliteConnectionFactory connectionFactory) : IPlaybackStateRepository
{
    public async Task<PlaybackState?> GetAsync(int audiobookId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<PlaybackStateRow>(
            """
            SELECT AudiobookId, CurrentFile, PositionMs, IsCompleted, UpdatedAt
            FROM PlaybackState WHERE AudiobookId = @AudiobookId;
            """,
            new { AudiobookId = audiobookId });
        return row?.ToModel();
    }

    public async Task SaveAsync(PlaybackState state, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(
            """
            INSERT INTO PlaybackState (AudiobookId, CurrentFile, PositionMs, IsCompleted, UpdatedAt)
            VALUES (@AudiobookId, @CurrentFile, @PositionMs, @IsCompleted, @UpdatedAt)
            ON CONFLICT (AudiobookId) DO UPDATE SET
                CurrentFile = excluded.CurrentFile,
                PositionMs  = excluded.PositionMs,
                IsCompleted = excluded.IsCompleted,
                UpdatedAt   = excluded.UpdatedAt;
            """,
            new
            {
                state.AudiobookId,
                state.CurrentFile,
                PositionMs = SqliteFormat.ToMilliseconds(state.Position),
                IsCompleted = state.IsCompleted ? 1 : 0,
                UpdatedAt = SqliteFormat.ToText(state.UpdatedAt),
            });
    }

    public async Task ResetAsync(int audiobookId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(
            "DELETE FROM PlaybackState WHERE AudiobookId = @AudiobookId;", new { AudiobookId = audiobookId });
    }

    private sealed class PlaybackStateRow
    {
        public long AudiobookId { get; init; }

        public string CurrentFile { get; init; } = string.Empty;

        public long PositionMs { get; init; }

        public long IsCompleted { get; init; }

        public string UpdatedAt { get; init; } = string.Empty;

        public PlaybackState ToModel() => new(
            (int)AudiobookId,
            CurrentFile,
            SqliteFormat.ToTimeSpan(PositionMs),
            IsCompleted != 0,
            SqliteFormat.ToDateTimeOffset(UpdatedAt));
    }
}
