using System.Device.Gpio;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using StoryBox.Core.Hardware;
using StoryBox.Core.Model;

namespace StoryBox.Hardware.Gpio;

/// <summary>
/// One physical button (connected to GND, internal pull-up, pressed = Low) with its own debouncing.
/// </summary>
/// <remarks>
/// <c>Iot.Device.Button.GpioButton</c> is not used: with bouncing contacts it raised clicks on press, lost the
/// release and started several holding timers. Here every edge only restarts a short settle timer; when it
/// elapses, the actual pin level is read and only a change of this stable level counts as press or release.
/// A single hold timer runs while the button is stably pressed. Click vs. long press is decided by
/// <see cref="ButtonGestureTracker"/>. With log level Debug, the number of edges (bouncing), stable changes and
/// results are logged with milliseconds since creation.
/// </remarks>
internal sealed class GpioButtonInput : IDisposable
{
    /// <summary>Time without further edges before the level counts as stable.</summary>
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(30);

    private readonly GpioController _controller;
    private readonly int _pin;
    private readonly string _name;
    private readonly ILogger _logger;
    private readonly bool _trace;
    private readonly Action<InputEvent> _raise;
    private readonly ButtonGestureTracker _tracker;
    private readonly TimeSpan? _holdTime;
    private readonly Timer _settleTimer;
    private readonly Timer? _holdTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Lock _gate = new();

    private bool _stablePressed;
    private int _edges;
    private bool _disposed;

    public GpioButtonInput(ButtonConfig config, GpioController controller, Action<InputEvent> raise, ILogger logger)
    {
        _controller = controller;
        _pin = config.Pin;
        _name = config.Name;
        _logger = logger;
        _trace = logger.IsEnabled(LogLevel.Debug);
        _raise = raise;
        _tracker = new ButtonGestureTracker(config.Id);
        _holdTime = config.LongPressAction is not null && config.LongPressMs is { } ms
            ? TimeSpan.FromMilliseconds(ms)
            : null;

        _settleTimer = new Timer(_ => OnSettled(), null, Timeout.Infinite, Timeout.Infinite);
        _holdTimer = _holdTime is null ? null : new Timer(_ => OnHoldElapsed(), null, Timeout.Infinite, Timeout.Infinite);

        controller.OpenPin(_pin, PinMode.InputPullUp);
        try
        {
            // A button held down at startup does not count as press: the tracker ignores a release without press.
            _stablePressed = IsPressedNow();

            controller.RegisterCallbackForPinValueChangedEvent(_pin, PinEventTypes.Falling | PinEventTypes.Rising, OnEdge);
        }
        catch
        {
            ClosePin();
            DisposeTimers();
            throw;
        }

        Trace($"created (hold {(_holdTime is { } hold ? $"{hold.TotalMilliseconds} ms" : "off")}, " +
              $"settle {SettleTime.TotalMilliseconds} ms, {(_stablePressed ? "pressed" : "released")})");
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        DisposeTimers();

        try
        {
            _controller.UnregisterCallbackForPinValueChangedEvent(_pin, OnEdge);
        }
        catch (Exception ex)
        {
            // Known libgpiod v2 driver behaviour ("Device or resource busy"); the controller releases the pin.
            _logger.LogDebug(ex, "Unregistering the callback of button {Button} failed", _name);
        }

        ClosePin();
    }

    private void OnEdge(object sender, PinValueChangedEventArgs e)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _edges++;
            _settleTimer.Change(SettleTime, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnSettled()
    {
        InputEvent? inputEvent = null;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            var pressed = IsPressedNow();
            var edges = _edges;
            _edges = 0;

            if (pressed == _stablePressed)
            {
                Trace($"{edges} edge(s), level unchanged ({(pressed ? "pressed" : "released")}) - ignored");
                return;
            }

            _stablePressed = pressed;
            if (pressed)
            {
                Trace($"{edges} edge(s) -> pressed");
                _tracker.OnDown();

                // The physical press happened about one settle time earlier.
                if (_holdTime is { } hold)
                {
                    var due = hold - SettleTime;
                    _holdTimer!.Change(due > TimeSpan.Zero ? due : TimeSpan.Zero, Timeout.InfiniteTimeSpan);
                }
            }
            else
            {
                Trace($"{edges} edge(s) -> released");
                _holdTimer?.Change(Timeout.Infinite, Timeout.Infinite);
                inputEvent = _tracker.OnUp();
            }
        }

        Raise(inputEvent);
    }

    private void OnHoldElapsed()
    {
        InputEvent? inputEvent;
        lock (_gate)
        {
            if (_disposed || !_stablePressed)
            {
                return;
            }

            Trace("hold time reached");
            inputEvent = _tracker.OnHoldThresholdReached();
        }

        Raise(inputEvent);
    }

    private bool IsPressedNow() => _controller.Read(_pin) == PinValue.Low;

    private void Raise(InputEvent? inputEvent)
    {
        if (inputEvent is not null)
        {
            Trace($"=> {inputEvent}");
            _raise(inputEvent);
        }
    }

    private void DisposeTimers()
    {
        _settleTimer.Dispose();
        _holdTimer?.Dispose();
    }

    private void ClosePin()
    {
        try
        {
            if (_controller.IsPinOpen(_pin))
            {
                _controller.ClosePin(_pin);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Closing the pin of button {Button} failed", _name);
        }
    }

    private void Trace(string message)
    {
        if (_trace)
        {
            _logger.LogDebug("Button {Button} (GPIO{Pin}) +{Ms} ms: {Message}", _name, _pin, _clock.ElapsedMilliseconds, message);
        }
    }
}
