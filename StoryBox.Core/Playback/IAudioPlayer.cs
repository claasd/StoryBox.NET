namespace StoryBox.Core.Playback;

/// <summary>
/// Plays a single audio file. Playlist logic lives in <see cref="PlaybackController"/>.
/// </summary>
public interface IAudioPlayer
{
    /// <summary>Raised when the current file has played to the end. May be raised on any thread.</summary>
    event EventHandler? EndReached;

    bool IsPlaying { get; }

    /// <summary>Position in the current file. Can be set while paused.</summary>
    TimeSpan Position { get; set; }

    /// <summary>Volume in percent (0-100).</summary>
    int Volume { get; set; }

    /// <summary>Opens a file (paused, position 0).</summary>
    /// <returns>Duration of the file, <see cref="TimeSpan.Zero"/> if unknown.</returns>
    Task<TimeSpan> OpenAsync(string filePath, CancellationToken cancellationToken);

    void Play();

    void Pause();

    /// <summary>Stops playback and closes the file.</summary>
    void Stop();

    /// <summary>
    /// Selects the output device (id from <see cref="IAudioDeviceProvider"/>); <c>null</c> = default device.
    /// Applied immediately if possible, otherwise on the next playback start.
    /// </summary>
    void SetOutputDevice(string? deviceId);
}
