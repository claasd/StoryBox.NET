using StoryBox.Core.Model;

namespace StoryBox.Core.Hardware;

/// <summary>
/// Complete GPIO configuration: buttons plus the pins of rotary encoder, RFID reader and status LED.
/// </summary>
/// <param name="RfidChipSelect">SPI0 chip select line (0 = CE0/GPIO8, 1 = CE1/GPIO7).</param>
/// <param name="StatusLedPin">LED that lights while StoryBox is running; <c>null</c> = none.</param>
public sealed record HardwareConfiguration(
    IReadOnlyList<ButtonConfig> Buttons,
    int EncoderPinA,
    int EncoderPinB,
    int RfidResetPin,
    int RfidChipSelect,
    int? StatusLedPin = null);

public sealed record HardwareValidationResult(IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings)
{
    public bool IsValid => Errors.Count == 0;
}
