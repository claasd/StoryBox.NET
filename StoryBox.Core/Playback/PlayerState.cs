namespace StoryBox.Core.Playback;

public enum PlaybackStatus
{
    /// <summary>No audiobook loaded.</summary>
    Idle,
    Playing,
    Paused,

    /// <summary>Last track played to the end.</summary>
    Finished,

    /// <summary>Card is known but no audiobook is assigned (or it was deleted).</summary>
    CardNotAssigned,

    /// <summary>The assigned folder contains no tracks.</summary>
    NoTracks,
}

/// <summary>
/// Immutable snapshot of the player state for the UI. The position is not included because it changes
/// continuously; read it via <see cref="IPlayerStateProvider.Position"/>.
/// </summary>
public sealed record PlayerState(
    PlaybackStatus Status,
    string? CardUid,
    bool CardPresent,
    int? AudiobookId,
    string? AudiobookName,
    int TrackIndex,
    int TrackCount,
    string? TrackName,
    TimeSpan TrackDuration,
    int Volume,
    string? TrackDisplayName = null)
{
    public static PlayerState Initial { get; } =
        new(PlaybackStatus.Idle, null, false, null, null, 0, 0, null, TimeSpan.Zero, 0);
}
