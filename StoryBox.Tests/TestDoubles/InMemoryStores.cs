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
}

internal sealed class InMemoryAudiobookRepository : IAudiobookRepository
{
    public Dictionary<int, Audiobook> Audiobooks { get; } = [];

    public void Add(int id, string folderName) =>
        Audiobooks[id] = new Audiobook(id, folderName, folderName, DateTimeOffset.MinValue);

    public Task<Audiobook?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(Audiobooks.GetValueOrDefault(id));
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

internal sealed class FakeAudiobookLibrary : IAudiobookLibrary
{
    public Dictionary<string, List<string>> Folders { get; } = new(StringComparer.Ordinal);

    public IReadOnlyList<string> GetTracks(string folderName) =>
        Folders.TryGetValue(folderName, out var tracks) ? tracks : [];

    public string GetTrackPath(string folderName, string fileName) => $"{folderName}/{fileName}";
}
