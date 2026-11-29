using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StoryBox.Core;
using StoryBox.Core.Playback;

namespace StoryBox.Playback.Simulation;

/// <summary>
/// Player without audio output: the position advances with the clock and <see cref="EndReached"/>
/// is raised when the simulated duration is reached.
/// </summary>
public sealed class SimulatedAudioPlayer(
    IOptions<PlaybackOptions> options,
    TimeProvider timeProvider,
    ILogger<SimulatedAudioPlayer> logger) : IAudioPlayer, IAudioDeviceProvider, IDisposable
{
    private readonly Lock _gate = new();
    private readonly TimeSpan _trackDuration = TimeSpan.FromSeconds(options.Value.SimulatedTrackSeconds);

    private string? _file;
    private TimeSpan _offset;
    private long? _playStartedTimestamp;
    private ITimer? _endTimer;
    private long _timerGeneration;
    private int _volume;

    public event EventHandler? EndReached;

    public bool IsPlaying
    {
        get
        {
            lock (_gate)
            {
                return _playStartedTimestamp is not null;
            }
        }
    }

    public TimeSpan Position
    {
        get
        {
            lock (_gate)
            {
                return CurrentPosition();
            }
        }
        set
        {
            lock (_gate)
            {
                if (_file is null)
                {
                    return;
                }

                _offset = value < TimeSpan.Zero ? TimeSpan.Zero : value > _trackDuration ? _trackDuration : value;
                if (_playStartedTimestamp is not null)
                {
                    _playStartedTimestamp = timeProvider.GetTimestamp();
                    ScheduleEnd();
                }
            }
        }
    }

    public int Volume
    {
        get => Volatile.Read(ref _volume);
        set => Volatile.Write(ref _volume, Math.Clamp(value, 0, 100));
    }

    public Task<TimeSpan> OpenAsync(string filePath, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            StopCore();
            _file = filePath;
        }

        logger.LogDebug("Simulated open {File}", filePath);
        return Task.FromResult(_trackDuration);
    }

    public void Play()
    {
        lock (_gate)
        {
            if (_file is null || _playStartedTimestamp is not null)
            {
                return;
            }

            _playStartedTimestamp = timeProvider.GetTimestamp();
            ScheduleEnd();
        }
    }

    public void Pause()
    {
        lock (_gate)
        {
            if (_playStartedTimestamp is null)
            {
                return;
            }

            _offset = CurrentPosition();
            _playStartedTimestamp = null;
            CancelEnd();
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            StopCore();
        }
    }

    public void SetOutputDevice(string? deviceId) =>
        logger.LogDebug("Simulated output device {Device}", deviceId ?? "(default)");

    public IReadOnlyList<AudioDevice> GetDevices() => [new AudioDevice("simulated", CoreText.Get("Audio.SimulatedDevice"))];

    public void Dispose()
    {
        lock (_gate)
        {
            CancelEnd();
        }
    }

    private TimeSpan CurrentPosition()
    {
        if (_playStartedTimestamp is not { } started)
        {
            return _offset;
        }

        var position = _offset + timeProvider.GetElapsedTime(started);
        return position > _trackDuration ? _trackDuration : position;
    }

    private void StopCore()
    {
        CancelEnd();
        _file = null;
        _offset = TimeSpan.Zero;
        _playStartedTimestamp = null;
    }

    private void ScheduleEnd()
    {
        CancelEnd();
        var generation = ++_timerGeneration;
        _endTimer = timeProvider.CreateTimer(
            _ => OnEnd(generation), null, _trackDuration - _offset, Timeout.InfiniteTimeSpan);
    }

    private void CancelEnd()
    {
        _timerGeneration++;
        _endTimer?.Dispose();
        _endTimer = null;
    }

    private void OnEnd(long generation)
    {
        lock (_gate)
        {
            if (generation != _timerGeneration)
            {
                return;
            }

            _offset = _trackDuration;
            _playStartedTimestamp = null;
            _endTimer?.Dispose();
            _endTimer = null;
        }

        // Raise outside the lock: handlers may call back into the player.
        EndReached?.Invoke(this, EventArgs.Empty);
    }
}
