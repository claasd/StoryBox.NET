using StoryBox.Core.Library;
using StoryBox.Core.Model;
using StoryBox.Core.Persistence;

namespace StoryBox.Tests.TestDoubles;

internal sealed class InMemoryCardRepository : ICardRepository
{
    private int _nextId = 1;

    public Dictionary<string, Card> Cards { get; } = new(StringComparer.Ordinal);

    public void Add(string uid, int? audiobookId) =>
        Cards[uid] = new Card(_nextId++, uid, audiobookId, DateTimeOffset.MinValue);

    public Task<Card> RegisterScanAsync(string uid, CancellationToken cancellationToken)
    {
        var card = Cards.TryGetValue(uid, out var existing)
            ? existing with { LastSeenAt = DateTimeOffset.UtcNow }
            : new Card(_nextId++, uid, null, DateTimeOffset.UtcNow);
        Cards[uid] = card;
        return Task.FromResult(card);
    }

    public Task<IReadOnlyList<Card>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Card>>([.. Cards.Values]);

    public Task<bool> AssignAsync(int cardId, int? audiobookId, CancellationToken cancellationToken)
    {
        var card = Cards.Values.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
        {
            return Task.FromResult(false);
        }

        Cards[card.Uid] = card with { AudiobookId = audiobookId };
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(int cardId, CancellationToken cancellationToken)
    {
        var card = Cards.Values.FirstOrDefault(c => c.Id == cardId);
        return Task.FromResult(card is not null && Cards.Remove(card.Uid));
    }
}

internal sealed class InMemoryAudiobookRepository : IAudiobookRepository
{
    public Dictionary<int, Audiobook> Audiobooks { get; } = [];

    public void Add(int id, string folderName) =>
        Audiobooks[id] = new Audiobook(id, folderName, folderName, DateTimeOffset.MinValue);

    public Task<Audiobook?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(Audiobooks.GetValueOrDefault(id));

    public Task<Audiobook?> GetByFolderNameAsync(string folderName, CancellationToken cancellationToken) =>
        Task.FromResult(Audiobooks.Values.FirstOrDefault(
            a => string.Equals(a.FolderName, folderName, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<Audiobook>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Audiobook>>([.. Audiobooks.Values]);

    public Task<Audiobook> CreateAsync(string name, string folderName, CancellationToken cancellationToken)
    {
        var audiobook = new Audiobook(Audiobooks.Count + 1, name, folderName, DateTimeOffset.UtcNow);
        Audiobooks[audiobook.Id] = audiobook;
        return Task.FromResult(audiobook);
    }

    public Task<bool> RenameAsync(int id, string name, CancellationToken cancellationToken)
    {
        if (!Audiobooks.TryGetValue(id, out var audiobook))
        {
            return Task.FromResult(false);
        }

        Audiobooks[id] = audiobook with { Name = name };
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(Audiobooks.Remove(id));
}

internal sealed class InMemoryPlaybackStateRepository : IPlaybackStateRepository
{
    public Dictionary<int, PlaybackState> States { get; } = [];

    public int SaveCount { get; private set; }

    public Task<PlaybackState?> GetAsync(int audiobookId, CancellationToken cancellationToken) =>
        Task.FromResult(States.GetValueOrDefault(audiobookId));

    public Task SaveAsync(PlaybackState state, CancellationToken cancellationToken)
    {
        States[state.AudiobookId] = state;
        SaveCount++;
        return Task.CompletedTask;
    }

    public Task ResetAsync(int audiobookId, CancellationToken cancellationToken)
    {
        States.Remove(audiobookId);
        return Task.CompletedTask;
    }
}

internal sealed class InMemorySettingsStore : ISettingsStore
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

    public int SaveCount { get; private set; }

    public Task<IReadOnlyDictionary<string, string>> LoadAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>(Values));

    public Task SaveAsync(IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken)
    {
        foreach (var (key, value) in values)
        {
            Values[key] = value;
        }

        SaveCount++;
        return Task.CompletedTask;
    }
}

internal sealed class InMemoryButtonRepository(params ButtonConfig[] buttons) : IButtonRepository
{
    private readonly Dictionary<int, ButtonConfig> _buttons = buttons.ToDictionary(b => b.Id);

    public Task<IReadOnlyList<ButtonConfig>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ButtonConfig>>([.. _buttons.Values.OrderBy(b => b.Id)]);

    public Task<ButtonConfig> CreateAsync(ButtonConfig button, CancellationToken cancellationToken)
    {
        var created = button with { Id = _buttons.Count == 0 ? 1 : _buttons.Keys.Max() + 1 };
        _buttons[created.Id] = created;
        return Task.FromResult(created);
    }

    public Task<bool> UpdateAsync(ButtonConfig button, CancellationToken cancellationToken)
    {
        if (!_buttons.ContainsKey(button.Id))
        {
            return Task.FromResult(false);
        }

        _buttons[button.Id] = button;
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(_buttons.Remove(id));
}

internal sealed class FakeAudiobookLibrary : IAudiobookLibrary
{
    public Dictionary<string, List<string>> Folders { get; } = new(StringComparer.Ordinal);

    public IReadOnlyList<string> GetFolders() => [.. Folders.Keys.Order()];

    public void CreateFolder(string folderName) => Folders.TryAdd(folderName, []);

    public void DeleteFolder(string folderName) => Folders.Remove(folderName);

    public Task SaveTrackAsync(
        string folderName, string fileName, Stream content, long? length, bool overwrite, CancellationToken cancellationToken)
    {
        Folders.TryAdd(folderName, []);
        Folders[folderName].Add(fileName);
        return Task.CompletedTask;
    }

    public IReadOnlyList<string> GetTracks(string folderName) =>
        Folders.TryGetValue(folderName, out var tracks) ? tracks : [];

    public string GetTrackPath(string folderName, string fileName) => $"{folderName}/{fileName}";
}
