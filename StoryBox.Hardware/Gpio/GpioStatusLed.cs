using System.Device.Gpio;

namespace StoryBox.Hardware.Gpio;

/// <summary>
/// LED on a GPIO output (GPIO → resistor → LED → GND). Off when created, switched on with <see cref="TurnOn"/>,
/// off again when disposed (StoryBox stopped or hardware reconfigured).
/// </summary>
internal sealed class GpioStatusLed : IDisposable
{
    private readonly object _lock = new();
    private readonly int _pin;
    private readonly GpioController _controller;
    private bool _disposed;

    public GpioStatusLed(int pin, GpioController controller)
    {
        _pin = pin;
        _controller = controller;
        _controller.OpenPin(pin, PinMode.Output, PinValue.Low);
    }

    public void TurnOn()
    {
        lock (_lock)
        {
            if (!_disposed)
            {
                _controller.Write(_pin, PinValue.High);
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                _controller.Write(_pin, PinValue.Low);
            }
            finally
            {
                _controller.ClosePin(_pin);
            }
        }
    }
}
