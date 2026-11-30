using Microsoft.Extensions.Logging;
using StoryBox.Core.Playback;

namespace StoryBox.Playback.Vlc;

/// <summary>
/// <see cref="IAudioPlayer"/> on top of <see cref="IVlcEngine"/>.
/// <list type="bullet">
/// <item>VLC cannot seek before playback has started, so a position set after opening is kept
/// and passed as start time on <see cref="Play"/>.</item>
/// <item>Keeps its own playing state, because VLC's state changes asynchronously.</item>
/// <item>Re-applies the volume when playback starts (VLC may reset it for a new audio output).</item>
/// <item>A playback error is reported as <see cref="EndReached"/>, so the next track is played.</item>
/// </list>
/// </summary>
internal sealed class VlcAudioPlayer : IAudioPlayer, IAudioDeviceProvider, IDisposable
{
    private enum State
    {
        Closed,

        /// <summary>Opened or ended; playback (re)starts at the pending position.</summary>
        Ready,
        Playing,
        Paused,
    }

    private readonly IVlcEngine _engine;
    private readonly ILogger<VlcAudioPlayer> _logger;
    private readonly Lock _gate = new();

    private State _state = State.Closed;
    private string? _path;
    private TimeSpan _duration;
    private TimeSpan _pendingPosition;

    /// <summary>Started, but VLC has not reported "playing" yet; its time is not valid yet.</summary>
    private bool _awaitingStart;
    private int _volume;
    private string? _outputDevice;
    private int _disposed;

    public VlcAudioPlayer(IVlcEngine engine, ILogger<VlcAudioPlayer> logger)
    {
        _engine = engine;
        _logger = logger;
        _engine.EventRaised += OnEngineEvent;
    }

    public event EventHandler? EndReached;

    public bool IsPlaying
    {
        get
        {
            lock (_gate)
            {
                return _state == State.Playing;
            }
        }
    }

    public TimeSpan Position
    {
        get
        {
            lock (_gate)
            {
                if (_state is State.Closed or State.Ready || _awaitingStart)
                {
                    return _pendingPosition;
                }

                var time = _engine.TimeMs;
                return time >= 0 ? TimeSpan.FromMilliseconds(time) : _pendingPosition;
            }
        }
        set
        {
            lock (_gate)
            {
                var position = Clamp(value);
                switch (_state)
                {
                    case State.Ready:
                        _pendingPosition = position;
                        break;
                    case State.Playing or State.Paused when _awaitingStart:
                        // Not seekable yet: restart at the new position.
                        _pendingPosition = position;
                        _engine.Start(_path!, position);
                        break;
                    case State.Playing or State.Paused:
                        _engine.TimeMs = (long)position.TotalMilliseconds;
                        break;
                }
            }
        }
    }

    public int Volume
    {
        get => Volatile.Read(ref _volume);
        set
        {
            var volume = Math.Clamp(value, 0, 100);
            Volatile.Write(ref _volume, volume);
            _engine.Volume = volume;
        }
    }

    public async Task<TimeSpan> OpenAsync(string filePath, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_state != State.Closed)
            {
                _engine.Stop();
            }

            _state = State.Closed;
        }

        var duration = await _engine.ProbeDurationAsync(filePath, cancellationToken);

        lock (_gate)
        {
            _path = filePath;
            _duration = duration;
            _pendingPosition = TimeSpan.Zero;
            _awaitingStart = false;
            _state = State.Ready;
        }

        return duration;
    }

    public void Play()
    {
        lock (_gate)
        {
            switch (_state)
            {
                case State.Ready:
                    _state = State.Playing;
                    _awaitingStart = true;
                    _engine.Start(_path!, _pendingPosition);
                    break;
                case State.Paused:
                    _state = State.Playing;
                    _engine.SetPause(false);
                    break;
            }
        }
    }

    public void Pause()
    {
        lock (_gate)
        {
            if (_state != State.Playing)
            {
                return;
            }

            if (!_awaitingStart)
            {
                _pendingPosition = TimeSpan.FromMilliseconds(Math.Max(_engine.TimeMs, 0));
            }

            _state = State.Paused;
            _engine.SetPause(true);
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_state != State.Closed)
            {
                _engine.Stop();
            }

            _state = State.Closed;
            _path = null;
            _pendingPosition = TimeSpan.Zero;
            _awaitingStart = false;
        }
    }

    /// <summary>
    /// Passes a changed device to the engine (only on change; <c>null</c> = default takes effect after a restart).
    /// Under ALSA the engine uses it when libvlc is created, i.e. a later change takes effect after a restart.
    /// </summary>
    public void SetOutputDevice(string? deviceId)
    {
        lock (_gate)
        {
            if (deviceId is null || deviceId == _outputDevice)
            {
                return;
            }

            _logger.LogInformation("Audio output device {Device}", deviceId);
            _outputDevice = deviceId;
            _engine.SetOutputDevice(deviceId);
        }
    }

    public IReadOnlyList<AudioDevice> GetDevices() => _engine.GetOutputDevices();

    public void Dispose()
    {
        // Idempotent: the DI container may dispose the instance once per registered interface.
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _engine.EventRaised -= OnEngineEvent;
        _engine.Dispose();
    }

    private void OnEngineEvent(object? sender, VlcEvent vlcEvent)
    {
        bool raiseEnd;
        lock (_gate)
        {
            switch (vlcEvent)
            {
                case VlcEvent.Playing:
                    _awaitingStart = false;
                    if (_state == State.Paused)
                    {
                        // Pause was requested before VLC started; apply it now.
                        _engine.SetPause(true);
                    }

                    // A new audio output (track change, new libvlc instance) may have reset the volume.
                    _engine.Volume = Volatile.Read(ref _volume);
                    return;

                case VlcEvent.Error:
                    _logger.LogWarning("Playback error in {Path}, skipping to the next track", _path);
                    break;
            }

            raiseEnd = _state is State.Playing or State.Paused;
            _state = State.Ready;
            _awaitingStart = false;
            _pendingPosition = _duration;
        }

        if (raiseEnd)
        {
            EndReached?.Invoke(this, EventArgs.Empty);
        }
    }

    private TimeSpan Clamp(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        return _duration > TimeSpan.Zero && value > _duration ? _duration : value;
    }
}
