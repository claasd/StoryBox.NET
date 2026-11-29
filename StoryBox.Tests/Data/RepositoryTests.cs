using Microsoft.Extensions.Time.Testing;
using StoryBox.Core.Input;
using StoryBox.Core.Model;
using StoryBox.Data.Repositories;

namespace StoryBox.Tests.Data;

public sealed class RepositoryTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Start);
    private TestDatabase _db = null!;
    private CardRepository _cards = null!;
    private AudiobookRepository _audiobooks = null!;
    private PlaybackStateRepository _states = null!;
    private ButtonRepository _buttons = null!;
    private SettingsStore _settings = null!;

    private static CancellationToken Ct => CancellationToken.None;

    public async Task InitializeAsync()
    {
        _db = await TestDatabase.CreateMigratedAsync();
        _cards = new CardRepository(_db.ConnectionFactory, _time);
        _audiobooks = new AudiobookRepository(_db.ConnectionFactory, _time);
        _states = new PlaybackStateRepository(_db.ConnectionFactory);
        _buttons = new ButtonRepository(_db.ConnectionFactory);
        _settings = new SettingsStore(_db.ConnectionFactory);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    // --- Cards ---

    [Fact]
    public async Task RegisterScan_CreatesCardOnce_AndUpdatesLastSeen()
    {
        var first = await _cards.RegisterScanAsync("04A1B2C3", Ct);
        _time.Advance(TimeSpan.FromMinutes(5));
        var second = await _cards.RegisterScanAsync("04A1B2C3", Ct);

        Assert.Equal(first.Id, second.Id);
        Assert.Null(second.AudiobookId);
        Assert.Equal(Start, first.LastSeenAt);
        Assert.Equal(Start.AddMinutes(5), second.LastSeenAt);
        Assert.Single(await _cards.GetAllAsync(Ct));
    }

    [Fact]
    public async Task RegisterScan_KeepsAssignment()
    {
        var book = await _audiobooks.CreateAsync("Buch", "buch", Ct);
        var card = await _cards.RegisterScanAsync("A", Ct);
        await _cards.AssignAsync(card.Id, book.Id, Ct);

        var rescanned = await _cards.RegisterScanAsync("A", Ct);

        Assert.Equal(book.Id, rescanned.AudiobookId);
    }

    [Fact]
    public async Task GetAll_OrdersByLastSeenDescending()
    {
        await _cards.RegisterScanAsync("OLD", Ct);
        _time.Advance(TimeSpan.FromSeconds(1));
        await _cards.RegisterScanAsync("NEW", Ct);

        Assert.Equal(["NEW", "OLD"], (await _cards.GetAllAsync(Ct)).Select(c => c.Uid));
    }

    [Fact]
    public async Task Assign_UnknownCard_ReturnsFalse() =>
        Assert.False(await _cards.AssignAsync(999, null, Ct));

    [Fact]
    public async Task Delete_RemovesCard()
    {
        var card = await _cards.RegisterScanAsync("A", Ct);

        Assert.True(await _cards.DeleteAsync(card.Id, Ct));
        Assert.Empty(await _cards.GetAllAsync(Ct));
        Assert.False(await _cards.DeleteAsync(card.Id, Ct));
    }

    // --- Audiobooks ---

    [Fact]
    public async Task Audiobook_CreateGetRename()
    {
        var created = await _audiobooks.CreateAsync("Das Buch", "das-buch", Ct);

        Assert.Equal(created, await _audiobooks.GetByIdAsync(created.Id, Ct));
        Assert.Equal(created, await _audiobooks.GetByFolderNameAsync("DAS-BUCH", Ct));
        Assert.True(await _audiobooks.RenameAsync(created.Id, "Neuer Name", Ct));
        Assert.Equal("Neuer Name", (await _audiobooks.GetByIdAsync(created.Id, Ct))!.Name);
    }

    [Fact]
    public async Task Audiobook_DuplicateFolder_IgnoringCase_Throws()
    {
        await _audiobooks.CreateAsync("A", "folder", Ct);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _audiobooks.CreateAsync("B", "FOLDER", Ct));
    }

    [Fact]
    public async Task Audiobook_GetAll_SortedByNameIgnoringCase()
    {
        await _audiobooks.CreateAsync("b", "1", Ct);
        await _audiobooks.CreateAsync("A", "2", Ct);
        await _audiobooks.CreateAsync("C", "3", Ct);

        Assert.Equal(["A", "b", "C"], (await _audiobooks.GetAllAsync(Ct)).Select(a => a.Name));
    }

    [Fact]
    public async Task Audiobook_Delete_UnassignsCardsAndDeletesState()
    {
        var book = await _audiobooks.CreateAsync("Buch", "buch", Ct);
        var card = await _cards.RegisterScanAsync("A", Ct);
        await _cards.AssignAsync(card.Id, book.Id, Ct);
        await _states.SaveAsync(new PlaybackState(book.Id, "01.mp3", TimeSpan.FromSeconds(5), false, Start), Ct);

        Assert.True(await _audiobooks.DeleteAsync(book.Id, Ct));

        Assert.Null((await _cards.GetAllAsync(Ct)).Single().AudiobookId);
        Assert.Null(await _states.GetAsync(book.Id, Ct));
    }

    // --- Playback state ---

    [Fact]
    public async Task PlaybackState_SaveOverwritesAndRoundTrips()
    {
        var book = await _audiobooks.CreateAsync("Buch", "buch", Ct);
        await _states.SaveAsync(new PlaybackState(book.Id, "01.mp3", TimeSpan.FromSeconds(1), false, Start), Ct);

        var expected = new PlaybackState(book.Id, "02.mp3", TimeSpan.FromMilliseconds(123_456), true, Start.AddHours(1));
        await _states.SaveAsync(expected, Ct);

        Assert.Equal(expected, await _states.GetAsync(book.Id, Ct));
    }

    [Fact]
    public async Task PlaybackState_Reset()
    {
        var book = await _audiobooks.CreateAsync("Buch", "buch", Ct);
        await _states.SaveAsync(new PlaybackState(book.Id, "01.mp3", TimeSpan.Zero, false, Start), Ct);

        await _states.ResetAsync(book.Id, Ct);

        Assert.Null(await _states.GetAsync(book.Id, Ct));
    }

    // --- Buttons ---

    [Fact]
    public async Task Buttons_DefaultsAreSeeded()
    {
        var buttons = await _buttons.GetAllAsync(Ct);

        Assert.Equal(
            [
                new ButtonConfig(1, "Zurück", 5, true, ButtonAction.Seek, -30, null, null, null),
                new ButtonConfig(2, "Vor", 6, true, ButtonAction.Seek, 30, null, null, null),
            ],
            buttons);
    }

    [Fact]
    public async Task Buttons_CreateUpdateDelete()
    {
        var created = await _buttons.CreateAsync(
            new ButtonConfig(0, "Play", 13, true, ButtonAction.PlayPause, null, ButtonAction.RestartBook, 5000, null), Ct);
        Assert.Equal(3, created.Id);

        var updated = created with { Pin = 19, Enabled = false, LongPressAction = null, LongPressMs = null };
        Assert.True(await _buttons.UpdateAsync(updated, Ct));
        Assert.Equal(updated, (await _buttons.GetAllAsync(Ct)).Single(b => b.Id == created.Id));

        Assert.True(await _buttons.DeleteAsync(created.Id, Ct));
        Assert.Equal(2, (await _buttons.GetAllAsync(Ct)).Count);
        Assert.False(await _buttons.UpdateAsync(updated, Ct));
    }

    [Fact]
    public async Task Buttons_PinsCanBeSwapped()
    {
        var buttons = await _buttons.GetAllAsync(Ct);

        Assert.True(await _buttons.UpdateAsync(buttons[0] with { Pin = 6 }, Ct));
        Assert.True(await _buttons.UpdateAsync(buttons[1] with { Pin = 5 }, Ct));
    }

    // --- Settings ---

    [Fact]
    public async Task Settings_SaveAndLoad()
    {
        await _settings.SaveAsync(new Dictionary<string, string> { ["a"] = "1", ["b"] = "2" }, Ct);
        await _settings.SaveAsync(new Dictionary<string, string> { ["a"] = "3" }, Ct);

        var values = await _settings.LoadAllAsync(Ct);

        Assert.Equal(new Dictionary<string, string> { ["a"] = "3", ["b"] = "2" }, values);
    }
}
