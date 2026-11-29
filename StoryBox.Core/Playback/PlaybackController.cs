using Microsoft.Extensions.Logging;
using StoryBox.Core.Commands;
using StoryBox.Core.Library;
using StoryBox.Core.Model;
using StoryBox.Core.Persistence;
using StoryBox.Core.Settings;

namespace StoryBox.Core.Playback;

/// <summary>
/// State machine for playback. Not thread-safe: <see cref="HandleAsync"/> must only be called
/// sequentially (by <see cref="CommandProcessor"/>). <see cref="Current"/> may be read from any thread.
/// </summary>
public sealed class PlaybackController(
    IAudioPlayer player,
    IAudiobookLibrary library,
    ICardRepository cards,
    IAudiobookRepository audiobooks,
    IPlaybackStateRepository playbackStates,
    ISettingsReader settings,
    TimeProvider timeProvider,
    ILogger<PlaybackController> logger) : IPlayerStateProvider
{
    private PlaybackStatus _status = PlaybackStatus.Idle;
    private string? _cardUid;
    private bool _cardPresent;
    private Audiobook? _audiobook;
    private IReadOnlyList<string> _tracks = [];
    private IReadOnlyList<string> _trackDisplayNames = [];
    private int _trackIndex;
    private TimeSpan _trackDuration;
    private long _trackGeneration;
    private volatile PlayerState _state = PlayerState.Initial;

    public event EventHandler<PlayerState>? StateChanged;

    public PlayerState Current => _state;

    public TimeSpan Position => player.Position;

    /// <summary>Identifies the currently opened track; used to detect stale <see cref="TrackEnded"/> events.</summary>
    public long TrackGeneration => Interlocked.Read(ref _trackGeneration);

    private bool IsLoaded => _status is PlaybackStatus.Playing or PlaybackStatus.Paused;

    public void Initialize()
    {
        player.Volume = ClampVolume(settings.Get(StoryBoxSettings.DefaultVolume));
        ApplyOutputDevice();
        Publish();
    }

    public Task HandleAsync(StoryBoxCommand command, CancellationToken cancellationToken) => command switch
    {
        CardPlaced c => OnCardPlacedAsync(c.Uid, cancellationToken),
        CardRemoved => OnCardRemovedAsync(cancellationToken),
        Play => PlayAsync(),
        Pause => PauseAsync(cancellationToken),
        PlayPause => _status == PlaybackStatus.Playing ? PauseAsync(cancellationToken) : PlayAsync(),
        Seek s => SeekAsync(TimeSpan.FromSeconds(s.Seconds), cancellationToken),
        NextTrack => NextTrackAsync(cancellationToken),
        PrevTrack => PrevTrackAsync(cancellationToken),
        RestartTrack => RestartTrackAsync(),
        RestartBook => RestartBookAsync(cancellationToken),
        VolumeChange v => SetVolumeAsync(player.Volume + v.Delta),
        SetVolume v => SetVolumeAsync(v.Volume),
        ApplySettings => ApplySettingsAsync(),
        TrackEnded e => OnTrackEndedAsync(e.Generation, cancellationToken),
        UnloadAudiobook u => UnloadAudiobookAsync(u.AudiobookId),
        SavePosition => _status == PlaybackStatus.Playing ? SaveAsync(cancellationToken) : Task.CompletedTask,
        _ => throw new NotSupportedException($"Unknown command {command.GetType().Name}"),
    };

    /// <summary>Saves the position and stops playback. Called on application shutdown.</summary>
    public async Task ShutdownAsync(CancellationToken cancellationToken)
    {
        if (IsLoaded)
        {
            await SaveAsync(cancellationToken);
        }

        player.Stop();
    }

    // --- Card handling ---

    private async Task OnCardPlacedAsync(string uid, CancellationToken ct)
    {
        _cardPresent = true;

        if (uid == _cardUid && IsLoaded)
        {
            RefreshTracks();
            if (_status == PlaybackStatus.Paused)
            {
                Rewind(settings.Get(StoryBoxSettings.ResumeRewindSeconds));
                player.Play();
                _status = PlaybackStatus.Playing;
            }

            Publish();
            return;
        }

        await UnloadAsync(ct);
        _cardUid = uid;

        var card = await cards.RegisterScanAsync(uid, ct);
        var audiobook = card.AudiobookId is { } id ? await audiobooks.GetByIdAsync(id, ct) : null;
        if (audiobook is null)
        {
            logger.LogInformation("Card {Uid} has no audiobook assigned", uid);
            _status = PlaybackStatus.CardNotAssigned;
            Publish();
            return;
        }

        _audiobook = audiobook;
        _tracks = library.GetTracks(audiobook.FolderName);
        _trackDisplayNames = TrackNames.ToDisplayNames(_tracks);
        if (_tracks.Count == 0)
        {
            logger.LogWarning("Audiobook {Name} ({Folder}) has no tracks", audiobook.Name, audiobook.FolderName);
            _status = PlaybackStatus.NoTracks;
            Publish();
            return;
        }

        var (index, position) = await GetResumePointAsync(audiobook.Id, ct);
        logger.LogInformation("Starting {Name} at track {Index} / {Position}", audiobook.Name, index, position);

        await OpenTrackAsync(index, position, ct);
        player.Play();
        _status = PlaybackStatus.Playing;
        Publish();
    }

    /// <summary>Picks up tracks added in the meantime (e.g. by upload), keeping the current track.</summary>
    private void RefreshTracks()
    {
        var current = _tracks[_trackIndex];
        var tracks = library.GetTracks(_audiobook!.FolderName);
        var index = -1;
        for (var i = 0; i < tracks.Count; i++)
        {
            if (tracks[i] == current)
            {
                index = i;
                break;
            }
        }

        if (index >= 0)
        {
            _tracks = tracks;
            _trackDisplayNames = TrackNames.ToDisplayNames(tracks);
            _trackIndex = index;
        }
    }

        private async Task OnCardRemovedAsync(CancellationToken ct)
    {
        _cardPresent = false;
        if (_status == PlaybackStatus.Playing)
        {
            await PauseAsync(ct);
            return;
        }

        Publish();
    }

    private async Task<(int Index, TimeSpan Position)> GetResumePointAsync(int audiobookId, CancellationToken ct)
    {
        var saved = await playbackStates.GetAsync(audiobookId, ct);
        if (saved is null || saved.IsCompleted)
        {
            return (0, TimeSpan.Zero);
        }

        var index = IndexOfTrack(saved.CurrentFile);
        if (index < 0)
        {
            logger.LogWarning("Saved track {File} not found, starting from the beginning", saved.CurrentFile);
            return (0, TimeSpan.Zero);
        }

        var rewind = TimeSpan.FromSeconds(settings.Get(StoryBoxSettings.ResumeRewindSeconds));
        return (index, Max(saved.Position - rewind, TimeSpan.Zero));
    }

    /// <summary>Saves the current audiobook (if any) and resets the state.</summary>
    private async Task UnloadAsync(CancellationToken ct)
    {
        if (IsLoaded)
        {
            await SaveAsync(ct);
        }

        player.Stop();
        _audiobook = null;
        _tracks = [];
        _trackDisplayNames = [];
        _trackIndex = 0;
        _trackDuration = TimeSpan.Zero;
        _status = PlaybackStatus.Idle;
    }

    private Task UnloadAudiobookAsync(int audiobookId)
    {
        if (_audiobook?.Id != audiobookId)
        {
            return Task.CompletedTask;
        }

        // No save: the audiobook is about to be deleted.
        player.Stop();
        _audiobook = null;
        _tracks = [];
        _trackDisplayNames = [];
        _trackIndex = 0;
        _trackDuration = TimeSpan.Zero;
        _status = PlaybackStatus.Idle;
        Publish();
        return Task.CompletedTask;
    }

    // --- Playback control ---

    private Task PlayAsync()
    {
        if (_status == PlaybackStatus.Paused)
        {
            player.Play();
            _status = PlaybackStatus.Playing;
            Publish();
        }

        return Task.CompletedTask;
    }

    private async Task PauseAsync(CancellationToken ct)
    {
        if (_status != PlaybackStatus.Playing)
        {
            return;
        }

        player.Pause();
        _status = PlaybackStatus.Paused;
        await SaveAsync(ct);
        Publish();
    }

    private async Task SeekAsync(TimeSpan offset, CancellationToken ct)
    {
        if (!IsLoaded)
        {
            return;
        }

        var target = player.Position + offset;

        if (target < TimeSpan.Zero)
        {
            while (target < TimeSpan.Zero && _trackIndex > 0)
            {
                await OpenTrackAsync(_trackIndex - 1, TimeSpan.Zero, ct);
                target += _trackDuration;
            }

            player.Position = Max(target, TimeSpan.Zero);
        }
        else
        {
            // Duration zero = unknown; then simply seek within the track.
            while (_trackDuration > TimeSpan.Zero && target >= _trackDuration)
            {
                if (_trackIndex == _tracks.Count - 1)
                {
                    await FinishAsync(ct);
                    return;
                }

                target -= _trackDuration;
                await OpenTrackAsync(_trackIndex + 1, TimeSpan.Zero, ct);
            }

            player.Position = target;
        }

        ResumeIfPlaying();
        Publish();
    }

    private async Task NextTrackAsync(CancellationToken ct)
    {
        if (!IsLoaded || _trackIndex >= _tracks.Count - 1)
        {
            return;
        }

        await OpenTrackAsync(_trackIndex + 1, TimeSpan.Zero, ct);
        ResumeIfPlaying();
        Publish();
    }

    private async Task PrevTrackAsync(CancellationToken ct)
    {
        if (!IsLoaded)
        {
            return;
        }

        if (_trackIndex == 0)
        {
            player.Position = TimeSpan.Zero;
        }
        else
        {
            await OpenTrackAsync(_trackIndex - 1, TimeSpan.Zero, ct);
            ResumeIfPlaying();
        }

        Publish();
    }

    private Task RestartTrackAsync()
    {
        if (IsLoaded)
        {
            player.Position = TimeSpan.Zero;
            Publish();
        }

        return Task.CompletedTask;
    }

    private async Task RestartBookAsync(CancellationToken ct)
    {
        if (_audiobook is null || _tracks.Count == 0)
        {
            return;
        }

        await OpenTrackAsync(0, TimeSpan.Zero, ct);
        player.Play();
        _status = PlaybackStatus.Playing;
        await SaveAsync(ct);
        Publish();
    }

    private Task ApplySettingsAsync()
    {
        ApplyOutputDevice();
        return SetVolumeAsync(player.Volume);
    }

    private void ApplyOutputDevice()
    {
        var device = settings.Get(StoryBoxSettings.AudioOutputDevice);
        player.SetOutputDevice(device.Length == 0 ? null : device);
    }

    private Task SetVolumeAsync(int volume)
    {
        var clamped = ClampVolume(volume);
        if (clamped != player.Volume)
        {
            player.Volume = clamped;
            Publish();
        }

        return Task.CompletedTask;
    }

    // --- Track end ---

    private async Task OnTrackEndedAsync(long generation, CancellationToken ct)
    {
        if (generation != TrackGeneration || _status != PlaybackStatus.Playing)
        {
            logger.LogDebug("Ignoring stale TrackEnded (generation {Generation})", generation);
            return;
        }

        if (_trackIndex < _tracks.Count - 1)
        {
            await OpenTrackAsync(_trackIndex + 1, TimeSpan.Zero, ct);
            player.Play();
            Publish();
        }
        else
        {
            await FinishAsync(ct);
        }
    }

    private async Task FinishAsync(CancellationToken ct)
    {
        logger.LogInformation("Audiobook {Name} finished", _audiobook?.Name);
        player.Stop();
        _status = PlaybackStatus.Finished;
        _trackIndex = 0;

        if (_audiobook is not null)
        {
            await playbackStates.SaveAsync(
                new PlaybackState(_audiobook.Id, _tracks[0], TimeSpan.Zero, IsCompleted: true, timeProvider.GetUtcNow()),
                ct);
        }

        Publish();
    }

    // --- Helpers ---

    private async Task OpenTrackAsync(int index, TimeSpan position, CancellationToken ct)
    {
        _trackIndex = index;
        Interlocked.Increment(ref _trackGeneration);
        _trackDuration = await player.OpenAsync(library.GetTrackPath(_audiobook!.FolderName, _tracks[index]), ct);

        if (position > TimeSpan.Zero)
        {
            player.Position = _trackDuration > TimeSpan.Zero && position >= _trackDuration
                ? TimeSpan.Zero
                : position;
        }
    }

    /// <summary>After opening another track the player is paused; continue if we were playing.</summary>
    private void ResumeIfPlaying()
    {
        if (_status == PlaybackStatus.Playing && !player.IsPlaying)
        {
            player.Play();
        }
    }

    private void Rewind(int seconds) =>
        player.Position = Max(player.Position - TimeSpan.FromSeconds(seconds), TimeSpan.Zero);

    private Task SaveAsync(CancellationToken ct) =>
        playbackStates.SaveAsync(
            new PlaybackState(_audiobook!.Id, _tracks[_trackIndex], player.Position, IsCompleted: false, timeProvider.GetUtcNow()),
            ct);

    private int ClampVolume(int volume) =>
        Math.Clamp(volume, settings.Get(StoryBoxSettings.MinVolume), settings.Get(StoryBoxSettings.MaxVolume));

    private int IndexOfTrack(string fileName)
    {
        for (var i = 0; i < _tracks.Count; i++)
        {
            if (string.Equals(_tracks[i], fileName, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;

    private void Publish()
    {
        var hasTracks = _audiobook is not null && _tracks.Count > 0;
        _state = new PlayerState(
            _status,
            _cardUid,
            _cardPresent,
            _audiobook?.Id,
            _audiobook?.Name,
            _trackIndex,
            _tracks.Count,
            hasTracks ? _tracks[_trackIndex] : null,
            _trackDuration,
            player.Volume,
            hasTracks && _trackIndex < _trackDisplayNames.Count ? _trackDisplayNames[_trackIndex] : null);

        StateChanged?.Invoke(this, _state);
    }
}
