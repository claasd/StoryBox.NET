using System.Device.Gpio;
using Iot.Device.Button;
using StoryBox.Core.Hardware;
using StoryBox.Core.Model;

namespace StoryBox.Hardware.Gpio;

/// <summary>
/// One physical button (pull-up, active low). Uses ButtonDown/ButtonUp/Holding of
/// <see cref="GpioButton"/>; click vs. long press is decided by <see cref="ButtonGestureTracker"/>.
/// </summary>
internal sealed class GpioButtonInput : IDisposable
{
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(50);

    // Double press is disabled, but ButtonBase requires doublePress >= 3 × debounce time.
    private static readonly TimeSpan UnusedDoublePress = TimeSpan.FromMilliseconds(500);

    private readonly GpioButton _button;
    private readonly ButtonGestureTracker _tracker;
    private readonly Action<InputEvent> _raise;
    private readonly Lock _gate = new();

    public GpioButtonInput(ButtonConfig config, GpioController controller, Action<InputEvent> raise)
    {
        _raise = raise;
        _tracker = new ButtonGestureTracker(config.Id);

        var holding = config.LongPressAction is not null && config.LongPressMs is { } ms
            ? TimeSpan.FromMilliseconds(ms)
            : TimeSpan.FromSeconds(2); // unused, holding is disabled below

        _button = new GpioButton(
            config.Pin,
            doublePress: UnusedDoublePress,
            holding: holding,
            isPullUp: true,
            hasExternalResistor: false,
            gpio: controller,
            shouldDispose: false,
            debounceTime: Debounce)
        {
            IsDoublePressEnabled = false,
            IsHoldingEnabled = config.LongPressAction is not null,
        };

        _button.ButtonDown += OnDown;
        _button.ButtonUp += OnUp;
        _button.Holding += OnHolding;
    }

    public void Dispose()
    {
        _button.ButtonDown -= OnDown;
        _button.ButtonUp -= OnUp;
        _button.Holding -= OnHolding;
        _button.Dispose();
    }

    private void OnDown(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            _tracker.OnDown();
        }
    }

    private void OnUp(object? sender, EventArgs e)
    {
        InputEvent? inputEvent;
        lock (_gate)
        {
            inputEvent = _tracker.OnUp();
        }

        Raise(inputEvent);
    }

    private void OnHolding(object? sender, ButtonHoldingEventArgs e)
    {
        if (e.HoldingState != ButtonHoldingState.Started)
        {
            return;
        }

        InputEvent? inputEvent;
        lock (_gate)
        {
            inputEvent = _tracker.OnHoldThresholdReached();
        }

        Raise(inputEvent);
    }

    private void Raise(InputEvent? inputEvent)
    {
        if (inputEvent is not null)
        {
            _raise(inputEvent);
        }
    }
}
