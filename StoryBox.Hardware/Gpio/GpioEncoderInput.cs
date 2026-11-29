using System.Device.Gpio;
using Iot.Device.RotaryEncoder;
using StoryBox.Core.Hardware;

namespace StoryBox.Hardware.Gpio;

/// <summary>
/// Rotary encoder: evaluates the falling edge of pin A, i.e. one step per detent.
/// The direction can be inverted by swapping pin A and B.
/// </summary>
internal sealed class GpioEncoderInput : IDisposable
{
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(5);

    private readonly QuadratureRotaryEncoder _encoder;
    private readonly Action<InputEvent> _raise;
    private readonly Lock _gate = new();
    private long _lastCount;

    public GpioEncoderInput(int pinA, int pinB, GpioController controller, Action<InputEvent> raise)
    {
        _raise = raise;
        _encoder = new QuadratureRotaryEncoder(
            pinA, pinB, PinEventTypes.Falling, pulsesPerRotation: 20, controller, shouldDispose: false)
        {
            Debounce = Debounce,
        };
        _encoder.PulseCountChanged += OnPulseCountChanged;
    }

    public void Dispose()
    {
        _encoder.PulseCountChanged -= OnPulseCountChanged;
        _encoder.Dispose();
    }

    private void OnPulseCountChanged(object? sender, RotaryEncoderEventArgs e)
    {
        int steps;
        lock (_gate)
        {
            var count = (long)_encoder.PulseCount;
            steps = (int)(count - _lastCount);
            _lastCount = count;
        }

        if (steps != 0)
        {
            _raise(new EncoderRotated(steps));
        }
    }
}
