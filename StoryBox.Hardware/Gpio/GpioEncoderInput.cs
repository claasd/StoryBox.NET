using System.Device.Gpio;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using StoryBox.Core.Hardware;

namespace StoryBox.Hardware.Gpio;

/// <summary>
/// Rotary encoder (e.g. KY-040) with its own quadrature decoding; one step per detent.
/// </summary>
/// <remarks>
/// <c>Iot.Device.RotaryEncoder.QuadratureRotaryEncoder</c> is not used: it evaluates only the falling edge of
/// pin A and reads pin B at that moment, so contact bouncing while turning slowly produced steps in the wrong
/// direction. Here every change of A or B is evaluated as Gray code transition (±1, impossible jumps are
/// ignored), bouncing cancels out (+1/−1). A step is reported when the encoder is back in its detent position
/// (A and B high), in the direction of the transitions since the last detent. The direction can be inverted
/// by swapping pin A and B. With log level Debug, transitions and steps are logged.
/// </remarks>
internal sealed class GpioEncoderInput : IDisposable
{
    /// <summary>State with A and B high: the detent (rest) position of a KY-040.</summary>
    private const int DetentState = 0b11;

    /// <summary>Minimum net transitions between two detents to count as step (a full detent has four).</summary>
    private const int MinTransitionsPerStep = 2;

    /// <summary>Change per transition, index = previous state * 4 + new state (state = A &lt;&lt; 1 | B).</summary>
    private static readonly int[] TransitionDelta =
    [
        0, -1, +1, 0,
        +1, 0, 0, -1,
        -1, 0, 0, +1,
        0, +1, -1, 0,
    ];

    private readonly GpioController _controller;
    private readonly int _pinA;
    private readonly int _pinB;
    private readonly Action<InputEvent> _raise;
    private readonly ILogger _logger;
    private readonly bool _trace;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Lock _gate = new();

    private int _state;
    private int _sum;
    private int _transitions;
    private int _invalid;
    private bool _disposed;

    public GpioEncoderInput(int pinA, int pinB, GpioController controller, Action<InputEvent> raise, ILogger logger)
    {
        _controller = controller;
        _pinA = pinA;
        _pinB = pinB;
        _raise = raise;
        _logger = logger;
        _trace = logger.IsEnabled(LogLevel.Debug);

        try
        {
            controller.OpenPin(pinA, PinMode.InputPullUp);
            controller.OpenPin(pinB, PinMode.InputPullUp);
            _state = ReadState();
            controller.RegisterCallbackForPinValueChangedEvent(pinA, PinEventTypes.Falling | PinEventTypes.Rising, OnEdge);
            controller.RegisterCallbackForPinValueChangedEvent(pinB, PinEventTypes.Falling | PinEventTypes.Rising, OnEdge);
        }
        catch
        {
            ClosePins();
            throw;
        }

        Trace($"created (state {Format(_state)})");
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

        foreach (var pin in new[] { _pinA, _pinB })
        {
            try
            {
                _controller.UnregisterCallbackForPinValueChangedEvent(pin, OnEdge);
            }
            catch (Exception ex)
            {
                // Known libgpiod v2 driver behaviour ("Device or resource busy"); the controller releases the pin.
                _logger.LogDebug(ex, "Unregistering the encoder callback of GPIO{Pin} failed", pin);
            }
        }

        ClosePins();
    }

    private void OnEdge(object sender, PinValueChangedEventArgs e)
    {
        int? step = null;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            var state = ReadState();
            if (state == _state)
            {
                return; // bounce already settled back, nothing changed
            }

            var delta = TransitionDelta[(_state * 4) + state];
            if (delta == 0)
            {
                _invalid++; // both pins changed at once: direction unknown
            }
            else
            {
                _sum += delta;
                _transitions++;
            }

            _state = state;

            if (state == DetentState)
            {
                if (Math.Abs(_sum) >= MinTransitionsPerStep)
                {
                    step = Math.Sign(_sum);
                }

                Trace($"detent: {_transitions} transition(s), sum {_sum:+0;-0;0}, {_invalid} invalid" +
                      (step is { } s ? $" => step {s:+0;-0}" : " => no step"));
                _sum = 0;
                _transitions = 0;
                _invalid = 0;
            }
        }

        if (step is { } steps)
        {
            _raise(new EncoderRotated(steps));
        }
    }

    /// <summary>State = A &lt;&lt; 1 | B (1 = high).</summary>
    private int ReadState() =>
        ((_controller.Read(_pinA) == PinValue.High ? 1 : 0) << 1) | (_controller.Read(_pinB) == PinValue.High ? 1 : 0);

    private void ClosePins()
    {
        foreach (var pin in new[] { _pinA, _pinB })
        {
            try
            {
                if (_controller.IsPinOpen(pin))
                {
                    _controller.ClosePin(pin);
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Closing encoder pin GPIO{Pin} failed", pin);
            }
        }
    }

    private static string Format(int state) => $"A={(state >> 1) & 1} B={state & 1}";

    private void Trace(string message)
    {
        if (_trace)
        {
            _logger.LogDebug("Encoder (GPIO{PinA}/{PinB}) +{Ms} ms: {Message}", _pinA, _pinB, _clock.ElapsedMilliseconds, message);
        }
    }
}
