using Microsoft.Extensions.Logging.Abstractions;
using StoryBox.Playback.Vlc;

namespace StoryBox.Tests.Playback;

/// <summary>Logic of <see cref="VlcAudioPlayer"/> without libvlc.</summary>
public sealed class VlcAudioPlayerTests : IDisposable
{
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(5);

    private readonly FakeVlcEngine _engine = new() { Duration = Duration };
    private readonly VlcAudioPlayer _player;
    private int _endCount;

    public VlcAudioPlayerTests()
    {
        _player = new VlcAudioPlayer(_engine, NullLogger<VlcAudioPlayer>.Instance);
        _player.EndReached += (_, _) => _endCount++;
    }

    private async Task OpenAsync() => await _player.OpenAsync("a.mp3", CancellationToken.None);

    [Fact]
    public async Task Open_ReturnsProbedDuration_AndIsNotPlaying()
    {
        Assert.Equal(Duration, await _player.OpenAsync("a.mp3", CancellationToken.None));
        Assert.False(_player.IsPlaying);
        Assert.Empty(_engine.Starts);
    }

    [Fact]
    public async Task PositionSetBeforePlay_IsPassedAsStartTime()
    {
        await OpenAsync();
        _player.Position = TimeSpan.FromSeconds(42);

        _player.Play();

        Assert.Equal([("a.mp3", TimeSpan.FromSeconds(42))], _engine.Starts);
        Assert.True(_player.IsPlaying);
    }

    [Fact]
    public async Task Position_WhileAwaitingStart_ReturnsPendingPosition()
    {
        await OpenAsync();
        _player.Position = TimeSpan.FromSeconds(42);
        _player.Play();
        _engine.TimeMs = 0; // VLC reports 0 until playback really starts

        Assert.Equal(TimeSpan.FromSeconds(42), _player.Position);

        _engine.Raise(VlcEvent.Playing);
        _engine.TimeMs = 43_000;
        Assert.Equal(TimeSpan.FromSeconds(43), _player.Position);
    }

    [Fact]
    public async Task Seek_WhileAwaitingStart_RestartsAtNewPosition()
    {
        await OpenAsync();
        _player.Play();

        _player.Position = TimeSpan.FromSeconds(10);

        Assert.Equal(TimeSpan.FromSeconds(10), _engine.Starts[^1].Start);
    }

    [Fact]
    public async Task Seek_WhilePlaying_SetsEngineTime()
    {
        await OpenAsync();
        _player.Play();
        _engine.Raise(VlcEvent.Playing);

        _player.Position = TimeSpan.FromSeconds(10);

        Assert.Equal(10_000, _engine.TimeMs);
        Assert.Single(_engine.Starts);
    }

    [Fact]
    public async Task Position_IsClampedToDuration()
    {
        await OpenAsync();

        _player.Position = TimeSpan.FromHours(1);

        Assert.Equal(Duration, _player.Position);
    }

    [Fact]
    public async Task PauseAndResume_UseSetPause()
    {
        await OpenAsync();
        _player.Play();
        _engine.Raise(VlcEvent.Playing);

        _player.Pause();
        Assert.False(_player.IsPlaying);
        Assert.Equal([true], _engine.PauseCalls);

        _player.Play();
        Assert.True(_player.IsPlaying);
        Assert.Equal([true, false], _engine.PauseCalls);
        Assert.Single(_engine.Starts);
    }

    [Fact]
    public async Task PauseBeforeVlcStarted_IsReappliedOnPlaying()
    {
        await OpenAsync();
        _player.Play();
        _player.Pause();

        _engine.Raise(VlcEvent.Playing);

        Assert.Equal([true, true], _engine.PauseCalls);
    }

    [Fact]
    public async Task Volume_IsClamped_AndReappliedOnPlaying()
    {
        await OpenAsync();
        _player.Volume = 150;
        Assert.Equal(100, _player.Volume);

        _player.Volume = 30;
        _engine.Volume = -1; // VLC reset it
        _player.Play();
        _engine.Raise(VlcEvent.Playing);

        Assert.Equal(30, _engine.Volume);
    }

    [Fact]
    public async Task Ended_RaisesEndReached_AndAllowsReplayFromPosition()
    {
        await OpenAsync();
        _player.Play();
        _engine.Raise(VlcEvent.Playing);

        _engine.Raise(VlcEvent.Ended);

        Assert.Equal(1, _endCount);
        Assert.False(_player.IsPlaying);
        Assert.Equal(Duration, _player.Position);

        _player.Position = TimeSpan.Zero;
        _player.Play();
        Assert.Equal(2, _engine.Starts.Count);
    }

    [Fact]
    public async Task Error_IsReportedAsEndReached()
    {
        await OpenAsync();
        _player.Play();

        _engine.Raise(VlcEvent.Error);

        Assert.Equal(1, _endCount);
    }

    [Fact]
    public async Task EndedAfterStop_IsIgnored()
    {
        await OpenAsync();
        _player.Play();
        _player.Stop();

        _engine.Raise(VlcEvent.Ended);

        Assert.Equal(0, _endCount);
    }

    [Fact]
    public async Task Open_StopsPreviousPlayback()
    {
        await OpenAsync();
        _player.Play();

        await _player.OpenAsync("b.mp3", CancellationToken.None);

        Assert.Equal(1, _engine.StopCount);
        Assert.False(_player.IsPlaying);
    }

    [Fact]
    public async Task OutputDevice_IsPassedOnlyOnChange()
    {
        _player.SetOutputDevice("plughw:CARD=Bar,DEV=0");
        Assert.Equal(["plughw:CARD=Bar,DEV=0"], _engine.DeviceCalls);

        for (var track = 0; track < 3; track++)
        {
            await OpenAsync();
            _player.Play();
            _engine.Raise(VlcEvent.Playing);
        }

        _player.SetOutputDevice("plughw:CARD=Bar,DEV=0"); // e.g. after another settings change
        Assert.Equal(["plughw:CARD=Bar,DEV=0"], _engine.DeviceCalls);
        Assert.Equal(3, _engine.Starts.Count);

        _player.SetOutputDevice("plughw:CARD=Other,DEV=0"); // real change: passed on, no restart of playback
        Assert.Equal(["plughw:CARD=Bar,DEV=0", "plughw:CARD=Other,DEV=0"], _engine.DeviceCalls);
        Assert.Equal(3, _engine.Starts.Count);
    }

    public void Dispose() => _player.Dispose();

    private sealed class FakeVlcEngine : IVlcEngine
    {
        public event EventHandler<VlcEvent>? EventRaised;

        public TimeSpan Duration { get; init; }

        public List<(string Path, TimeSpan Start)> Starts { get; } = [];

        public List<bool> PauseCalls { get; } = [];

        public int StopCount { get; private set; }

        public long TimeMs { get; set; } = -1;

        public int Volume { get; set; }

        public Task<TimeSpan> ProbeDurationAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult(Duration);

        public void Start(string path, TimeSpan startTime) => Starts.Add((path, startTime));

        public void SetPause(bool pause) => PauseCalls.Add(pause);

        public void Stop() => StopCount++;

        public IReadOnlyList<StoryBox.Core.Playback.AudioDevice> GetOutputDevices() => [];

        public List<string> DeviceCalls { get; } = [];

        public void SetOutputDevice(string deviceId) => DeviceCalls.Add(deviceId);

        public void Raise(VlcEvent vlcEvent) => EventRaised?.Invoke(this, vlcEvent);

        public void Dispose()
        {
        }
    }
}
