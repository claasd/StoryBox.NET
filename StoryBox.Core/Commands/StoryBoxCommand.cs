namespace StoryBox.Core.Commands;

/// <summary>
/// Command for the central command queue. All inputs (RFID, buttons, encoder, web UI, player)
/// are translated into commands and processed sequentially.
/// </summary>
public abstract record StoryBoxCommand
{
    /// <summary>
    /// Optional; completed by the <see cref="CommandProcessor"/> after the command was handled.
    /// Use <see cref="CommandQueueExtensions.EnqueueAndWaitAsync"/>.
    /// </summary>
    public TaskCompletionSource? Completion { get; init; }
}

// --- RFID ---

public sealed record CardPlaced(string Uid) : StoryBoxCommand;

public sealed record CardRemoved : StoryBoxCommand;

// --- Playback control ---

public sealed record Play : StoryBoxCommand;

public sealed record Pause : StoryBoxCommand;

public sealed record PlayPause : StoryBoxCommand;

/// <summary>Seeks relative to the current position. Crosses track boundaries.</summary>
public sealed record Seek(int Seconds) : StoryBoxCommand;

public sealed record NextTrack : StoryBoxCommand;

public sealed record PrevTrack : StoryBoxCommand;

public sealed record RestartTrack : StoryBoxCommand;

public sealed record RestartBook : StoryBoxCommand;

// --- Volume (percent, 0-100) ---

public sealed record VolumeChange(int Delta) : StoryBoxCommand;

public sealed record SetVolume(int Volume) : StoryBoxCommand;

// --- Internal ---

/// <summary>
/// The player reached the end of a track. <paramref name="Generation"/> identifies the opened track,
/// so a stale event (e.g. after a seek into another track) is ignored.
/// </summary>
public sealed record TrackEnded(long Generation) : StoryBoxCommand;

/// <summary>Stops and unloads the audiobook if it is the current one (e.g. before it is deleted).</summary>
public sealed record UnloadAudiobook(int AudiobookId) : StoryBoxCommand;

/// <summary>Periodic save of the current position.</summary>
public sealed record SavePosition : StoryBoxCommand;

/// <summary>Settings changed; re-apply limits (e.g. volume range).</summary>
public sealed record ApplySettings : StoryBoxCommand;
