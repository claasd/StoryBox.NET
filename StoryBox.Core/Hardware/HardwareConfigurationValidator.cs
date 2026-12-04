using StoryBox.Core.Input;
using StoryBox.Core.Model;

namespace StoryBox.Core.Hardware;

public static class HardwareConfigurationValidator
{
    public const int MinPin = 2;
    public const int MaxPin = 27;
    public const int MinLongPressMs = 300;
    public const int MaxLongPressMs = 30_000;

    /// <summary>SPI0 (MISO, MOSI, SCLK, CE0, CE1), used by the RFID reader.</summary>
    public static IReadOnlySet<int> ReservedPins { get; } = new HashSet<int> { 7, 8, 9, 10, 11 };

    /// <summary>Pins with a special function; value = resource key of the reason.</summary>
    private static readonly Dictionary<int, string> DiscouragedPins = new()
    {
        [2] = "Hw.Reason.I2c",
        [3] = "Hw.Reason.I2c",
        [14] = "Hw.Reason.Uart",
        [15] = "Hw.Reason.Uart",
    };

    public static HardwareValidationResult Validate(HardwareConfiguration configuration)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var usages = new List<(int Pin, string Owner)>();

        foreach (var button in configuration.Buttons)
        {
            var name = string.IsNullOrWhiteSpace(button.Name)
                ? CoreText.Format("Hw.Owner.Button", button.Id)
                : button.Name.Trim();
            if (string.IsNullOrWhiteSpace(button.Name))
            {
                errors.Add(CoreText.Format("Hw.Error.NameMissing", name));
            }

            usages.Add((button.Pin, name));
            ValidateButton(button, name, errors);
        }

        usages.Add((configuration.EncoderPinA, CoreText.Get("Hw.Owner.EncoderA")));
        usages.Add((configuration.EncoderPinB, CoreText.Get("Hw.Owner.EncoderB")));
        usages.Add((configuration.RfidResetPin, CoreText.Get("Hw.Owner.RfidReset")));
        if (configuration.StatusLedPin is { } ledPin)
        {
            usages.Add((ledPin, CoreText.Get("Hw.Owner.StatusLed")));
        }

        if (configuration.RfidChipSelect is not (0 or 1))
        {
            errors.Add(CoreText.Get("Hw.Error.ChipSelect"));
        }

        foreach (var (pin, owner) in usages)
        {
            if (pin < MinPin || pin > MaxPin)
            {
                errors.Add(CoreText.Format("Hw.Error.PinInvalid", owner, pin, MinPin, MaxPin));
            }
            else if (ReservedPins.Contains(pin))
            {
                errors.Add(CoreText.Format("Hw.Error.PinReserved", owner, pin));
            }
            else if (DiscouragedPins.TryGetValue(pin, out var reason))
            {
                warnings.Add(CoreText.Format("Hw.Warning.PinDiscouraged", owner, pin, CoreText.Get(reason)));
            }
        }

        foreach (var group in usages.GroupBy(u => u.Pin).Where(g => g.Count() > 1))
        {
            errors.Add(CoreText.Format("Hw.Error.PinDuplicate", group.Key, string.Join(", ", group.Select(u => u.Owner))));
        }

        return new HardwareValidationResult(errors, warnings);
    }

    private static void ValidateButton(ButtonConfig button, string name, List<string> errors)
    {
        ValidateParameter(button.ClickAction, button.ClickParam, CoreText.Format("Hw.Owner.Click", name), errors);
        ValidateParameter(button.LongPressAction, button.LongPressParam, CoreText.Format("Hw.Owner.LongPress", name), errors);

        if (button.LongPressAction is not null && button.LongPressMs is null)
        {
            errors.Add(CoreText.Format("Hw.Error.HoldMissing", name));
        }
        else if (button.LongPressAction is null && button.LongPressMs is not null)
        {
            errors.Add(CoreText.Format("Hw.Error.HoldWithoutAction", name));
        }
        else if (button.LongPressMs is { } ms && (ms < MinLongPressMs || ms > MaxLongPressMs))
        {
            errors.Add(CoreText.Format("Hw.Error.HoldRange", name, MinLongPressMs, MaxLongPressMs));
        }
    }

    private static void ValidateParameter(ButtonAction? action, int? parameter, string owner, List<string> errors)
    {
        if (action is not { } a || parameter is not { } value || ActionDefinitions.Get(a).Parameter is not { } definition)
        {
            return;
        }

        if (value < definition.Min || value > definition.Max)
        {
            errors.Add(CoreText.Format("Hw.Error.ParamRange", owner, definition.Label, definition.Min, definition.Max));
        }
    }
}
