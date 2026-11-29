using StoryBox.Core.Hardware;

namespace StoryBox.NET.Components.Shared;

/// <summary>BCM GPIO numbers and their physical header pins (Raspberry Pi 40-pin header).</summary>
public static class GpioPins
{
    private static readonly Dictionary<int, int> PhysicalPins = new()
    {
        [2] = 3, [3] = 5, [4] = 7, [5] = 29, [6] = 31, [7] = 26, [8] = 24, [9] = 21, [10] = 19,
        [11] = 23, [12] = 32, [13] = 33, [14] = 8, [15] = 10, [16] = 36, [17] = 11, [18] = 12,
        [19] = 35, [20] = 38, [21] = 40, [22] = 15, [23] = 16, [24] = 18, [25] = 22, [26] = 37, [27] = 13,
    };

    /// <summary>Pins that can be assigned (SPI pins excluded).</summary>
    public static IReadOnlyList<int> Assignable { get; } =
    [
        .. Enumerable.Range(HardwareConfigurationValidator.MinPin,
                HardwareConfigurationValidator.MaxPin - HardwareConfigurationValidator.MinPin + 1)
            .Where(p => !HardwareConfigurationValidator.ReservedPins.Contains(p)),
    ];

    public static string Label(int gpio) =>
        PhysicalPins.TryGetValue(gpio, out var physical) ? $"GPIO{gpio} (Pin {physical})" : $"GPIO{gpio}";
}
