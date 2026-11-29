namespace StoryBox.Core.Hardware;

/// <summary>
/// Reads and saves the GPIO configuration. All changes go through this service so that
/// listeners (hardware, input mapping) are notified.
/// </summary>
public interface IHardwareConfigurationService
{
    /// <summary>Raised after a successful save. May be raised on any thread.</summary>
    event EventHandler? Changed;

    Task<HardwareConfiguration> GetAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Validates and saves the configuration. Buttons with <c>Id &lt;= 0</c> are created,
    /// buttons missing in the list are deleted. Nothing is saved if validation fails.
    /// </summary>
    Task<HardwareValidationResult> SaveAsync(HardwareConfiguration configuration, CancellationToken cancellationToken);
}
