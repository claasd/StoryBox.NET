using StoryBox.Core.Model;

namespace StoryBox.Core.Hardware;

/// <summary>
/// Complete GPIO configuration: buttons plus the pins of rotary encoder and RFID reader.
/// </summary>
/// <param name="RfidChipSelect">SPI0 chip select line (0 = CE0/GPIO8, 1 = CE1/GPIO7).</param>
public sealed record HardwareConfiguration(
    IReadOnlyList<ButtonConfig> Buttons,
    int EncoderPinA,
    int EncoderPinB,
    int RfidResetPin,
    int RfidChipSelect);

public sealed record HardwareValidationResult(IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings)
{
    public bool IsValid => Errors.Count == 0;
}
