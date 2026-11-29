using StoryBox.Core.Playback;

namespace StoryBox.Tests.TestDoubles;

internal sealed class FakeAudioPlayer : IAudioPlayer
{
    public static readonly TimeSpan DefaultDuration = TimeSpan.FromMinutes(10);

    public event EventHandler? EndReached;

    public Dictionary<string, TimeSpan> Durations { get; } = new(StringComparer.Ordinal);

    public List<string> OpenHistory { get; } = [];

    public string? OpenedFile { get; private set; }

    public bool IsPlaying { get; private set; }

    public TimeSpan Position { get; set; }

    public int Volume { get; set; }

    public Task<TimeSpan> OpenAsync(string filePath, CancellationToken cancellationToken)
    {
        OpenedFile = filePath;
        OpenHistory.Add(filePath);
        IsPlaying = false;
        Position = TimeSpan.Zero;
        return Task.FromResult(Durations.GetValueOrDefault(filePath, DefaultDuration));
    }

    public void Play() => IsPlaying = OpenedFile is not null;

    public void Pause() => IsPlaying = false;

    public void Stop()
    {
        OpenedFile = null;
        IsPlaying = false;
        Position = TimeSpan.Zero;
    }

    public string? OutputDevice { get; private set; }

    public void SetOutputDevice(string? deviceId) => OutputDevice = deviceId;

    public void RaiseEndReached() => EndReached?.Invoke(this, EventArgs.Empty);
}
