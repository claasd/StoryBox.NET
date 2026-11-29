using Dapper;
using StoryBox.Core.Input;
using StoryBox.Core.Model;
using StoryBox.Core.Persistence;

namespace StoryBox.Data.Repositories;

internal sealed class ButtonRepository(SqliteConnectionFactory connectionFactory) : IButtonRepository
{
    private const string Columns =
        "Id, Name, Pin, Enabled, ClickAction, ClickParam, LongPressAction, LongPressMs, LongPressParam";

    public async Task<IReadOnlyList<ButtonConfig>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<ButtonRow>($"SELECT {Columns} FROM Button ORDER BY Id;");
        return [.. rows.Select(r => r.ToModel())];
    }

    public async Task<ButtonConfig> CreateAsync(ButtonConfig button, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleAsync<ButtonRow>(
            $"""
             INSERT INTO Button (Name, Pin, Enabled, ClickAction, ClickParam, LongPressAction, LongPressMs, LongPressParam)
             VALUES (@Name, @Pin, @Enabled, @ClickAction, @ClickParam, @LongPressAction, @LongPressMs, @LongPressParam)
             RETURNING {Columns};
             """,
            ToParameters(button));
        return row.ToModel();
    }

    public async Task<bool> UpdateAsync(ButtonConfig button, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(
            """
            UPDATE Button SET
                Name = @Name, Pin = @Pin, Enabled = @Enabled,
                ClickAction = @ClickAction, ClickParam = @ClickParam,
                LongPressAction = @LongPressAction, LongPressMs = @LongPressMs, LongPressParam = @LongPressParam
            WHERE Id = @Id;
            """,
            ToParameters(button));
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        return await connection.ExecuteAsync("DELETE FROM Button WHERE Id = @Id;", new { Id = id }) > 0;
    }

    private static object ToParameters(ButtonConfig button) => new
    {
        button.Id,
        button.Name,
        button.Pin,
        Enabled = button.Enabled ? 1 : 0,
        ClickAction = SqliteFormat.ToText(button.ClickAction),
        button.ClickParam,
        LongPressAction = SqliteFormat.ToText(button.LongPressAction),
        button.LongPressMs,
        button.LongPressParam,
    };

    private sealed class ButtonRow
    {
        public long Id { get; init; }

        public string Name { get; init; } = string.Empty;

        public long Pin { get; init; }

        public long Enabled { get; init; }

        public string? ClickAction { get; init; }

        public long? ClickParam { get; init; }

        public string? LongPressAction { get; init; }

        public long? LongPressMs { get; init; }

        public long? LongPressParam { get; init; }

        public ButtonConfig ToModel() => new(
            (int)Id,
            Name,
            (int)Pin,
            Enabled != 0,
            SqliteFormat.ToEnum<ButtonAction>(ClickAction),
            (int?)ClickParam,
            SqliteFormat.ToEnum<ButtonAction>(LongPressAction),
            (int?)LongPressMs,
            (int?)LongPressParam);
    }
}
