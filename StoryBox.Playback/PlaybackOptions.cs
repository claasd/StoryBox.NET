namespace StoryBox.Playback;

public sealed class PlaybackOptions
{
    public const string SectionName = "Playback";

    /// <summary>Use a simulated player without audio output (development without VLC).</summary>
    public bool Simulate { get; init; }

    /// <summary>Duration the simulated player reports for every file.</summary>
    public int SimulatedTrackSeconds { get; init; } = 180;

    /// <summary>VLC audio output module, e.g. <c>alsa</c> or <c>dummy</c>. Empty = VLC default.</summary>
    public string? AudioOutput { get; init; }

    /// <summary>ALSA device, e.g. <c>plughw:CARD=Device,DEV=0</c>. Requires <see cref="AudioOutput"/> = <c>alsa</c>.</summary>
    public string? AudioDevice { get; init; }

    /// <summary>Additional libvlc command line options.</summary>
    public string[] ExtraVlcOptions { get; init; } = [];
}
