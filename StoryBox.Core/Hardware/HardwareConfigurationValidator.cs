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

    private static readonly Dictionary<int, string> DiscouragedPins = new()
    {
        [2] = "I2C (fester Pull-up)",
        [3] = "I2C (fester Pull-up)",
        [14] = "UART",
        [15] = "UART",
    };

    public static HardwareValidationResult Validate(HardwareConfiguration configuration)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var usages = new List<(int Pin, string Owner)>();

        foreach (var button in configuration.Buttons)
        {
            var name = string.IsNullOrWhiteSpace(button.Name) ? $"Taste {button.Id}" : button.Name.Trim();
            if (string.IsNullOrWhiteSpace(button.Name))
            {
                errors.Add($"{name}: Name fehlt.");
            }

            usages.Add((button.Pin, name));
            ValidateButton(button, name, errors);
        }

        usages.Add((configuration.EncoderPinA, "Drehgeber A"));
        usages.Add((configuration.EncoderPinB, "Drehgeber B"));
        usages.Add((configuration.RfidResetPin, "RFID Reset"));

        if (configuration.RfidChipSelect is not (0 or 1))
        {
            errors.Add("RFID Chip-Select muss 0 (CE0) oder 1 (CE1) sein.");
        }

        foreach (var (pin, owner) in usages)
        {
            if (pin < MinPin || pin > MaxPin)
            {
                errors.Add($"{owner}: GPIO {pin} ist ungültig (erlaubt {MinPin}–{MaxPin}).");
            }
            else if (ReservedPins.Contains(pin))
            {
                errors.Add($"{owner}: GPIO {pin} ist für SPI (RFID-Leser) reserviert.");
            }
            else if (DiscouragedPins.TryGetValue(pin, out var reason))
            {
                warnings.Add($"{owner}: GPIO {pin} ist {reason} und nur bedingt geeignet.");
            }
        }

        foreach (var group in usages.GroupBy(u => u.Pin).Where(g => g.Count() > 1))
        {
            errors.Add($"GPIO {group.Key} ist mehrfach belegt: {string.Join(", ", group.Select(u => u.Owner))}.");
        }

        return new HardwareValidationResult(errors, warnings);
    }

    private static void ValidateButton(ButtonConfig button, string name, List<string> errors)
    {
        ValidateParameter(button.ClickAction, button.ClickParam, $"{name} (Klick)", errors);
        ValidateParameter(button.LongPressAction, button.LongPressParam, $"{name} (lang drücken)", errors);

        if (button.LongPressAction is not null && button.LongPressMs is null)
        {
            errors.Add($"{name}: Haltedauer fehlt.");
        }
        else if (button.LongPressAction is null && button.LongPressMs is not null)
        {
            errors.Add($"{name}: Haltedauer ohne Aktion.");
        }
        else if (button.LongPressMs is { } ms && (ms < MinLongPressMs || ms > MaxLongPressMs))
        {
            errors.Add($"{name}: Haltedauer muss zwischen {MinLongPressMs} und {MaxLongPressMs} ms liegen.");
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
            errors.Add($"{owner}: {definition.Label} muss zwischen {definition.Min} und {definition.Max} liegen.");
        }
    }
}
