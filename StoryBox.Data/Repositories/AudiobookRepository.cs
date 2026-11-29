using Dapper;
using Microsoft.Data.Sqlite;
using StoryBox.Core.Model;
using StoryBox.Core.Persistence;

namespace StoryBox.Data.Repositories;

internal sealed class AudiobookRepository(SqliteConnectionFactory connectionFactory, TimeProvider timeProvider)
    : IAudiobookRepository
{
    private const string Columns = "Id, Name, FolderName, CreatedAt";
    private const int SqliteConstraintUnique = 2067;

    public async Task<Audiobook?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<AudiobookRow>(
            $"SELECT {Columns} FROM Audiobook WHERE Id = @Id;", new { Id = id });
        return row?.ToModel();
    }

    public async Task<Audiobook?> GetByFolderNameAsync(string folderName, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<AudiobookRow>(
            $"SELECT {Columns} FROM Audiobook WHERE FolderName = @FolderName;", new { FolderName = folderName });
        return row?.ToModel();
    }

    public async Task<IReadOnlyList<Audiobook>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<AudiobookRow>(
            $"SELECT {Columns} FROM Audiobook ORDER BY Name COLLATE NOCASE, Id;");
        return [.. rows.Select(r => r.ToModel())];
    }

    public async Task<Audiobook> CreateAsync(string name, string folderName, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        try
        {
            var row = await connection.QuerySingleAsync<AudiobookRow>(
                $"""
                 INSERT INTO Audiobook (Name, FolderName, CreatedAt) VALUES (@Name, @FolderName, @Now)
                 RETURNING {Columns};
                 """,
                new { Name = name, FolderName = folderName, Now = SqliteFormat.ToText(timeProvider.GetUtcNow()) });
            return row.ToModel();
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == SqliteConstraintUnique)
        {
            throw new InvalidOperationException($"An audiobook with folder '{folderName}' already exists.", ex);
        }
    }

    public async Task<bool> RenameAsync(int id, string name, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        return await connection.ExecuteAsync(
            "UPDATE Audiobook SET Name = @Name WHERE Id = @Id;", new { Id = id, Name = name }) > 0;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        return await connection.ExecuteAsync("DELETE FROM Audiobook WHERE Id = @Id;", new { Id = id }) > 0;
    }

    private sealed class AudiobookRow
    {
        public long Id { get; init; }

        public string Name { get; init; } = string.Empty;

        public string FolderName { get; init; } = string.Empty;

        public string CreatedAt { get; init; } = string.Empty;

        public Audiobook ToModel() => new((int)Id, Name, FolderName, SqliteFormat.ToDateTimeOffset(CreatedAt));
    }
}
