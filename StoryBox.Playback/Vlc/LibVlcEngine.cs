using System.Globalization;
using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StoryBox.Core.Playback;

namespace StoryBox.Playback.Vlc;

/// <summary>
/// <see cref="IVlcEngine"/> on top of LibVLCSharp. Rule: never call into libvlc from a libvlc event
/// callback (deadlock); callbacks only capture the event and dispatch it.
/// </summary>
internal sealed class LibVlcEngine : IVlcEngine
{
    private static readonly int ProbeTimeoutMs = 5000;

    private readonly ILogger<LibVlcEngine> _logger;
    private readonly string? _audioOutput;
    private readonly LibVLC _libVlc;
    private readonly MediaPlayer _player;
    private readonly bool _logEnabled;
    private readonly Lock _dispatchGate = new();
    private Task _dispatchChain = Task.CompletedTask;
    private Media? _media;
    private (string Path, Media Media)? _probed;
    private long _mediaToken;

    public LibVlcEngine(IOptions<PlaybackOptions> options, ILogger<LibVlcEngine> logger)
    {
        _logger = logger;
        _audioOutput = string.IsNullOrWhiteSpace(options.Value.AudioOutput) ? null : options.Value.AudioOutput.Trim();
        var vlcOptions = BuildOptions(options.Value, logger);
        logger.LogInformation("Initializing libvlc ({Options})", string.Join(' ', vlcOptions));

        try
        {
            LibVLCSharp.Shared.Core.Initialize();
            _libVlc = new LibVLC(vlcOptions);
        }
        catch (Exception ex) when (ex is VLCException or DllNotFoundException or TypeInitializationException)
        {
            throw new InvalidOperationException(
                "libvlc could not be loaded. On Raspberry Pi OS install it with " +
                "'sudo apt install libvlc-dev vlc-plugin-base'.", ex);
        }

        // The log callback marshals C varargs; on Linux ARM64 (Raspberry Pi) this crashes the process natively
        // (SIGSEGV on startup). Therefore it is opt-in.
        _logEnabled = options.Value.VlcLog;
        if (_logEnabled)
        {
            _libVlc.Log += OnVlcLog;
        }

        _player = new MediaPlayer(_libVlc);
        logger.LogInformation("libvlc {Version} initialized ({Options})", _libVlc.Version, string.Join(' ', vlcOptions));
    }

    public event EventHandler<VlcEvent>? EventRaised;

    public long TimeMs
    {
        get => _player.Time;
        set => _player.Time = value;
    }

    public int Volume
    {
        set => _player.Volume = value;
    }

    public async Task<TimeSpan> ProbeDurationAsync(string path, CancellationToken cancellationToken)
    {
        var media = new Media(_libVlc, path, FromType.FromPath);
        MediaParsedStatus status;
        try
        {
            // Parse completes on a libvlc thread. Without a synchronization context the continuation would run
            // inline inside the libvlc callback, so disposing the media or calling Play() there crashes libvlc
            // natively. ForceYielding moves the continuation to the thread pool.
            status = await media.Parse(MediaParseOptions.ParseLocal, ProbeTimeoutMs, cancellationToken)
                .ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        }
        catch
        {
            media.Dispose();
            throw;
        }

        // Keep the parsed media for Start() instead of disposing it right away (libvlc may still be
        // finishing the parse callback); it is disposed when replaced.
        _probed?.Media.Dispose();
        _probed = (path, media);

        if (status != MediaParsedStatus.Done || media.Duration <= 0)
        {
            _logger.LogWarning("Could not determine duration of {Path} ({Status})", path, status);
            return TimeSpan.Zero;
        }

        return TimeSpan.FromMilliseconds(media.Duration);
    }

    public void Start(string path, TimeSpan startTime)
    {
        Media media;
        if (_probed is { } probed && probed.Path == path)
        {
            media = probed.Media;
            _probed = null;
        }
        else
        {
            media = new Media(_libVlc, path, FromType.FromPath);
        }

        if (startTime > TimeSpan.Zero)
        {
            media.AddOption(":start-time=" + startTime.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture));
        }

        var token = Interlocked.Increment(ref _mediaToken);
        media.StateChanged += (_, e) => OnMediaStateChanged(token, e.State);

        var previous = _media;
        _media = media;
        _player.Media = media;
        previous?.Dispose();

        if (!_player.Play())
        {
            _logger.LogWarning("libvlc refused to play {Path}", path);
            Dispatch(token, VlcEvent.Error);
        }
    }

    public void SetPause(bool pause) => _player.SetPause(pause);

    public IReadOnlyList<AudioDevice> GetOutputDevices()
    {
        // The player only enumerates devices once an output exists; otherwise ask the output module directly.
        var devices = _player.AudioOutputDeviceEnum;
        if (devices.Length == 0)
        {
            var module = _audioOutput ?? (OperatingSystem.IsWindows() ? "mmdevice" : "alsa");
            devices = _libVlc.AudioOutputDevices(module);
        }

        return
        [
            .. devices
                .Where(d => !string.IsNullOrEmpty(d.DeviceIdentifier))
                .Select(d => new AudioDevice(d.DeviceIdentifier, string.IsNullOrEmpty(d.Description) ? d.DeviceIdentifier : d.Description))
                .DistinctBy(d => d.Id),
        ];
    }

    public void SetOutputDevice(string deviceId) => _player.SetOutputDevice(deviceId);

    public void Stop()
    {
        Interlocked.Increment(ref _mediaToken);
        _player.Stop();
        _media?.Dispose();
        _media = null;
    }

    public void Dispose()
    {
        Stop();
        _probed?.Media.Dispose();
        _probed = null;
        _player.Dispose();
        if (_logEnabled)
        {
            _libVlc.Log -= OnVlcLog;
        }

        _libVlc.Dispose();
    }

    private void OnMediaStateChanged(long token, VLCState state)
    {
        var vlcEvent = state switch
        {
            VLCState.Playing => VlcEvent.Playing,
            VLCState.Ended => VlcEvent.Ended,
            VLCState.Error => VlcEvent.Error,
            _ => (VlcEvent?)null,
        };

        if (vlcEvent is { } e)
        {
            Dispatch(token, e);
        }
    }

    /// <summary>Raises the event on the thread pool, in order, if the media is still current.</summary>
    private void Dispatch(long token, VlcEvent vlcEvent)
    {
        lock (_dispatchGate)
        {
            _dispatchChain = _dispatchChain.ContinueWith(
                _ =>
                {
                    if (token != Interlocked.Read(ref _mediaToken))
                    {
                        return;
                    }

                    try
                    {
                        EventRaised?.Invoke(this, vlcEvent);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error in VLC event handler ({Event})", vlcEvent);
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default);
        }
    }

    private void OnVlcLog(object? sender, LogEventArgs e)
    {
        if (e.Level == LibVLCSharp.Shared.LogLevel.Error)
        {
            _logger.LogWarning("libvlc: {Module}: {Message}", e.Module, e.Message);
        }
    }

    private static string[] BuildOptions(PlaybackOptions options, ILogger logger)
    {
        var result = new List<string> { "--no-video", "--quiet" };

        if (!string.IsNullOrWhiteSpace(options.AudioOutput))
        {
            result.Add("--aout=" + options.AudioOutput.Trim());
        }

        if (!string.IsNullOrWhiteSpace(options.AudioDevice))
        {
            if (string.Equals(options.AudioOutput?.Trim(), "alsa", StringComparison.OrdinalIgnoreCase))
            {
                result.Add("--alsa-audio-device=" + options.AudioDevice.Trim());
            }
            else
            {
                logger.LogWarning("Playback:AudioDevice is only supported with Playback:AudioOutput = alsa; ignored");
            }
        }

        result.AddRange(options.ExtraVlcOptions.Where(o => !string.IsNullOrWhiteSpace(o)));
        return [.. result];
    }
}
