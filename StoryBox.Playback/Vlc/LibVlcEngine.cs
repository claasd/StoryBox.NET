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
/// <remarks>
/// ALSA output device: VLC recreates its audio output for every new media and forgets a device that was set at
/// runtime (sound goes to the default device after a track change). Therefore the device is passed as libvlc
/// option (<c>--alsa-audio-device</c>). The libvlc instance is created lazily on first use – after the settings
/// (and with them the device) are known – and never recreated: releasing a libvlc instance can hang on the
/// Raspberry Pi. A later device change therefore takes effect after a restart.
/// </remarks>
internal sealed class LibVlcEngine : IVlcEngine
{
    private static readonly int ProbeTimeoutMs = 5000;

    private readonly ILogger<LibVlcEngine> _logger;
    private readonly PlaybackOptions _options;
    private readonly string? _audioOutput;
    private readonly bool _isAlsa;
    private readonly Lock _dispatchGate = new();
    private Task _dispatchChain = Task.CompletedTask;
    private LibVLC? _libVlc;
    private MediaPlayer? _player;
    private int _volume = -1;
    private Media? _media;
    private (string Path, Media Media)? _probed;
    private long _mediaToken;

    /// <summary>Requested output device; <c>null</c> = default.</summary>
    private string? _device;

    /// <summary>Device the libvlc instance was created with (ALSA).</summary>
    private string? _instanceDevice;

    public LibVlcEngine(IOptions<PlaybackOptions> options, ILogger<LibVlcEngine> logger)
    {
        _logger = logger;
        _options = options.Value;
        _audioOutput = string.IsNullOrWhiteSpace(_options.AudioOutput) ? null : _options.AudioOutput.Trim();
        _isAlsa = string.Equals(_audioOutput, "alsa", StringComparison.OrdinalIgnoreCase);
        _device = string.IsNullOrWhiteSpace(_options.AudioDevice) ? null : _options.AudioDevice.Trim();

        if (_device is not null && !_isAlsa)
        {
            logger.LogWarning("Playback:AudioDevice is only supported with Playback:AudioOutput = alsa; ignored");
            _device = null;
        }

        try
        {
            LibVLCSharp.Shared.Core.Initialize();
        }
        catch (Exception ex) when (ex is VLCException or DllNotFoundException or TypeInitializationException)
        {
            throw LibVlcMissing(ex);
        }
    }

    public event EventHandler<VlcEvent>? EventRaised;

    public long TimeMs
    {
        get => _player?.Time ?? -1;
        set
        {
            if (_player is not null)
            {
                _player.Time = value;
            }
        }
    }

    public int Volume
    {
        set
        {
            _volume = value;
            if (_player is not null)
            {
                _player.Volume = value;
            }
        }
    }

    public async Task<TimeSpan> ProbeDurationAsync(string path, CancellationToken cancellationToken)
    {
        var media = new Media(EnsureInstance().LibVlc, path, FromType.FromPath);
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
        var (libVlc, player) = EnsureInstance();

        Media media;
        if (_probed is { } probed && probed.Path == path)
        {
            media = probed.Media;
            _probed = null;
        }
        else
        {
            media = new Media(libVlc, path, FromType.FromPath);
        }

        if (startTime > TimeSpan.Zero)
        {
            media.AddOption(":start-time=" + startTime.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture));
        }

        var token = Interlocked.Increment(ref _mediaToken);
        media.StateChanged += (_, e) => OnMediaStateChanged(token, e.State);

        var previous = _media;
        _media = media;
        player.Media = media;
        previous?.Dispose();

        if (!player.Play())
        {
            _logger.LogWarning("libvlc refused to play {Path}", path);
            Dispatch(token, VlcEvent.Error);
        }
    }

    public void SetPause(bool pause) => _player?.SetPause(pause);

    public IReadOnlyList<AudioDevice> GetOutputDevices()
    {
        var (libVlc, player) = EnsureInstance();

        // The player only enumerates devices once an output exists; otherwise ask the output module directly.
        var devices = player.AudioOutputDeviceEnum;
        if (devices.Length == 0)
        {
            var module = _audioOutput ?? (OperatingSystem.IsWindows() ? "mmdevice" : "alsa");
            devices = libVlc.AudioOutputDevices(module);
        }

        return
        [
            .. devices
                .Where(d => !string.IsNullOrEmpty(d.DeviceIdentifier))
                .Select(d => new AudioDevice(d.DeviceIdentifier, string.IsNullOrEmpty(d.Description) ? d.DeviceIdentifier : d.Description))
                .DistinctBy(d => d.Id),
        ];
    }

    /// <summary>
    /// ALSA: used when the libvlc instance is created; a change after that takes effect after a restart.
    /// Other outputs (Windows): applied at runtime.
    /// </summary>
    public void SetOutputDevice(string deviceId)
    {
        _device = deviceId;
        if (_player is null)
        {
            return;
        }

        if (!_isAlsa)
        {
            _player.SetOutputDevice(deviceId);
        }
        else if (deviceId != _instanceDevice)
        {
            _logger.LogInformation("Audio output device {Device} takes effect after a restart", deviceId);
        }
    }

    public void Stop()
    {
        Interlocked.Increment(ref _mediaToken);
        _player?.Stop();
        _media?.Dispose();
        _media = null;
    }

    /// <summary>
    /// Only stops playback. The libvlc instance is intentionally not released: releasing it can hang on the
    /// Raspberry Pi, which blocked the shutdown. Dispose is only called when the process ends anyway.
    /// </summary>
    public void Dispose() => Stop();

    private (LibVLC LibVlc, MediaPlayer Player) EnsureInstance()
    {
        if (_libVlc is null || _player is null)
        {
            (_libVlc, _player) = CreateInstance();
            if (_volume >= 0)
            {
                _player.Volume = _volume;
            }
        }

        return (_libVlc, _player);
    }

    private (LibVLC LibVlc, MediaPlayer Player) CreateInstance()
    {
        var vlcOptions = BuildOptions();
        _logger.LogInformation("Initializing libvlc ({Options})", string.Join(' ', vlcOptions));

        LibVLC libVlc;
        try
        {
            libVlc = new LibVLC(vlcOptions);
        }
        catch (Exception ex) when (ex is VLCException or DllNotFoundException or TypeInitializationException)
        {
            throw LibVlcMissing(ex);
        }

        // The log callback marshals C varargs; on Linux ARM64 (Raspberry Pi) this crashes the process natively
        // (SIGSEGV on startup). Therefore it is opt-in.
        if (_options.VlcLog)
        {
            libVlc.Log += OnVlcLog;
        }

        var player = new MediaPlayer(libVlc);
        _instanceDevice = _device;
        _logger.LogInformation("libvlc {Version} initialized", libVlc.Version);
        return (libVlc, player);
    }

    private void OnMediaStateChanged(long token, VLCState state)
    {
        _logger.LogDebug("VLC state {State} (media {Token})", state, token);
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

    private string[] BuildOptions()
    {
        var result = new List<string> { "--no-video", "--quiet" };

        if (_audioOutput is not null)
        {
            result.Add("--aout=" + _audioOutput);
        }

        if (_isAlsa && _device is not null)
        {
            result.Add("--alsa-audio-device=" + _device);
        }

        result.AddRange(_options.ExtraVlcOptions.Where(o => !string.IsNullOrWhiteSpace(o)));
        return [.. result];
    }

    private static InvalidOperationException LibVlcMissing(Exception inner) =>
        new("libvlc could not be loaded. On Raspberry Pi OS install it with " +
            "'sudo apt install libvlc-dev vlc-plugin-base'.", inner);
}
