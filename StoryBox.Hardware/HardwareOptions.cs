namespace StoryBox.Hardware;

public sealed class HardwareOptions
{
    public const string SectionName = "Hardware";

    /// <summary>
    /// Use simulated hardware instead of GPIO/SPI (for development on Windows).
    /// </summary>
    public bool UseFakes { get; init; }
}
