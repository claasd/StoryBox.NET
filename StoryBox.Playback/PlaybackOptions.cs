namespace StoryBox.Playback;

public sealed class PlaybackOptions
{
    public const string SectionName = "Playback";

    /// <summary>Use a simulated player without audio output (development without VLC).</summary>
    public bool Simulate { get; init; }

    /// <summary>Duration the simulated player reports for every file.</summary>
    public int SimulatedTrackSeconds { get; init; } = 180;
}
