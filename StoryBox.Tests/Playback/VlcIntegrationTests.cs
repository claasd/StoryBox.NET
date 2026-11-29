using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StoryBox.Playback;
using StoryBox.Playback.Vlc;

namespace StoryBox.Tests.Playback;

/// <summary>
/// Tests against the real libvlc (silent output). Skipped if libvlc is not available.
/// Uses generated WAV files, so no binary test data is needed.
/// </summary>
[Trait("Category", "Vlc")]
public sealed class VlcIntegrationTests : IDisposable
{
    private static readonly TimeSpan TrackLength = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly string _directory = Directory.CreateTempSubdirectory("storybox-vlc-").FullName;
    private readonly VlcAudioPlayer? _player;
    private readonly string? _skipReason;
    private readonly TaskCompletionSource _endReached = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public VlcIntegrationTests()
    {
        try
        {
            var engine = new LibVlcEngine(
                Options.Create(new PlaybackOptions { AudioOutput = "dummy" }),
                NullLogger<LibVlcEngine>.Instance);
            _player = new VlcAudioPlayer(engine, NullLogger<VlcAudioPlayer>.Instance);
            _player.EndReached += (_, _) => _endReached.TrySetResult();
        }
        catch (InvalidOperationException ex)
        {
            _skipReason = ex.Message;
        }
    }

    private VlcAudioPlayer Player
    {
        get
        {
            Skip.If(_skipReason is not null, _skipReason);
            return _player!;
        }
    }

    [SkippableFact]
    public async Task Open_ReportsDuration()
    {
        var duration = await Player.OpenAsync(CreateSilentWav("a.wav", TrackLength), CancellationToken.None);

        Assert.InRange(duration, TrackLength - TimeSpan.FromMilliseconds(100), TrackLength + TimeSpan.FromMilliseconds(100));
    }

    [SkippableFact]
    public async Task Play_RaisesEndReached()
    {
        await Player.OpenAsync(CreateSilentWav("a.wav", TrackLength), CancellationToken.None);

        Player.Play();

        await _endReached.Task.WaitAsync(Timeout);
        Assert.False(Player.IsPlaying);
    }

    [SkippableFact]
    public async Task StartPosition_IsApplied()
    {
        await Player.OpenAsync(CreateSilentWav("long.wav", TimeSpan.FromSeconds(30)), CancellationToken.None);
        Player.Position = TimeSpan.FromSeconds(20);

        Player.Play();
        await WaitUntil(() => Player.Position > TimeSpan.FromSeconds(20.2));

        Assert.InRange(Player.Position, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(25));
    }

    [SkippableFact]
    public async Task Pause_HoldsPosition_AndSeekWhilePaused()
    {
        await Player.OpenAsync(CreateSilentWav("long.wav", TimeSpan.FromSeconds(30)), CancellationToken.None);
        Player.Play();
        await WaitUntil(() => Player.Position > TimeSpan.FromMilliseconds(300));

        Player.Pause();
        var paused = Player.Position;
        await Task.Delay(500);
        Assert.InRange(Player.Position - paused, TimeSpan.Zero, TimeSpan.FromMilliseconds(150));

        Player.Position = TimeSpan.FromSeconds(10);
        await WaitUntil(() => Player.Position >= TimeSpan.FromSeconds(10));
        Assert.False(Player.IsPlaying);
    }

    // TODO: libvlc 3.0.24 (Windows) crashes natively (segfault) when playing a non-audio file.
    // Disabled until investigated; see open points of phase 4.
    [SkippableFact(Skip = "Broken: libvlc crashes natively on invalid files - to be investigated")]
    public async Task InvalidFile_IsReportedAsEndReached()
    {
        var path = Path.Combine(_directory, "broken.mp3");
        await File.WriteAllTextAsync(path, "this is not audio");

        await Player.OpenAsync(path, CancellationToken.None);
        Player.Play();

        await _endReached.Task.WaitAsync(Timeout);
    }

    public void Dispose()
    {
        _player?.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    private string CreateSilentWav(string name, TimeSpan length)
    {
        const int sampleRate = 8000;
        const short bitsPerSample = 16;
        const short channels = 1;
        var dataLength = (int)(length.TotalSeconds * sampleRate) * channels * bitsPerSample / 8;

        var path = Path.Combine(_directory, name);
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + dataLength);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * bitsPerSample / 8);
        writer.Write((short)(channels * bitsPerSample / 8));
        writer.Write(bitsPerSample);
        writer.Write("data"u8);
        writer.Write(dataLength);
        writer.Write(new byte[dataLength]);
        return path;
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var timeout = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < timeout, "Condition not reached in time.");
            await Task.Delay(50);
        }
    }
}
