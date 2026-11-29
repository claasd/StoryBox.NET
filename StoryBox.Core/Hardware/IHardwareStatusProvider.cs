namespace StoryBox.Core.Hardware;

/// <param name="Component">Display name, e.g. "RFID" or the button name.</param>
/// <param name="Message">Error or info text; <c>null</c> if everything is fine.</param>
public sealed record HardwareComponentStatus(string Component, bool Ok, string? Message = null);

/// <summary>State of the hardware components for display in the web UI.</summary>
public interface IHardwareStatusProvider
{
    /// <summary>May be raised on any thread.</summary>
    event EventHandler? Changed;

    IReadOnlyList<HardwareComponentStatus> Current { get; }
}
