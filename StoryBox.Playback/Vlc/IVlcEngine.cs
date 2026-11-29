using StoryBox.Core.Playback;

namespace StoryBox.Playback.Vlc;

internal enum VlcEvent
{
    Playing,
    Ended,
    Error,
}

/// <summary>
/// Thin wrapper around libvlc. Guarantees:
/// <list type="bullet">
/// <item><see cref="EventRaised"/> is raised in order and never on a libvlc thread,
/// so handlers may call back into the engine.</item>
/// <item>Events of a media that was replaced or stopped are dropped.</item>
/// </list>
/// </summary>
internal interface IVlcEngine : IDisposable
{
    event EventHandler<VlcEvent>? EventRaised;

    /// <summary>Current playback time in ms; -1 if nothing is playing.</summary>
    long TimeMs { get; set; }

    int Volume { set; }

    /// <summary>Reads the duration of a file without playing it.</summary>
    /// <returns>Duration, <see cref="TimeSpan.Zero"/> if unknown.</returns>
    Task<TimeSpan> ProbeDurationAsync(string path, CancellationToken cancellationToken);

    /// <summary>Starts playing <paramref name="path"/> at <paramref name="startTime"/> (replaces the current media).</summary>
    void Start(string path, TimeSpan startTime);

    void SetPause(bool pause);

    IReadOnlyList<AudioDevice> GetOutputDevices();

    /// <summary>Moves the audio output to the device (may only take effect while playing).</summary>
    void SetOutputDevice(string deviceId);

    void Stop();
}
