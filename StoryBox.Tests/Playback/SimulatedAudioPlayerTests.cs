using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using StoryBox.Playback;
using StoryBox.Playback.Simulation;

namespace StoryBox.Tests.Playback;

public sealed class SimulatedAudioPlayerTests : IDisposable
{
    private readonly FakeTimeProvider _time = new();
    private readonly SimulatedAudioPlayer _player;
    private int _endCount;

    public SimulatedAudioPlayerTests()
    {
        _player = new SimulatedAudioPlayer(
            Options.Create(new PlaybackOptions { SimulatedTrackSeconds = 60 }),
            _time,
            NullLogger<SimulatedAudioPlayer>.Instance);
        _player.EndReached += (_, _) => _endCount++;
    }

    [Fact]
    public async Task Open_ReturnsDuration_AndIsPaused()
    {
        var duration = await _player.OpenAsync("a.mp3", CancellationToken.None);

        Assert.Equal(TimeSpan.FromSeconds(60), duration);
        Assert.False(_player.IsPlaying);
        Assert.Equal(TimeSpan.Zero, _player.Position);
    }

    [Fact]
    public async Task Position_AdvancesOnlyWhilePlaying()
    {
        await _player.OpenAsync("a.mp3", CancellationToken.None);

        _player.Play();
        _time.Advance(TimeSpan.FromSeconds(10));
        _player.Pause();
        _time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(TimeSpan.FromSeconds(10), _player.Position);
    }

    [Fact]
    public async Task EndReached_IsRaisedAtEnd_ConsideringSeek()
    {
        await _player.OpenAsync("a.mp3", CancellationToken.None);
        _player.Play();
        _player.Position = TimeSpan.FromSeconds(50);

        _time.Advance(TimeSpan.FromSeconds(9));
        Assert.Equal(0, _endCount);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _endCount);
        Assert.False(_player.IsPlaying);
        Assert.Equal(TimeSpan.FromSeconds(60), _player.Position);
    }

    [Fact]
    public async Task EndReached_NotRaised_WhenPausedOrReopened()
    {
        await _player.OpenAsync("a.mp3", CancellationToken.None);
        _player.Play();
        _time.Advance(TimeSpan.FromSeconds(30));
        _player.Pause();
        _time.Advance(TimeSpan.FromSeconds(60));

        _player.Play();
        await _player.OpenAsync("b.mp3", CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(60));

        Assert.Equal(0, _endCount);
    }

    [Fact]
    public void Volume_IsClamped()
    {
        _player.Volume = 150;

        Assert.Equal(100, _player.Volume);
    }

    public void Dispose() => _player.Dispose();
}
