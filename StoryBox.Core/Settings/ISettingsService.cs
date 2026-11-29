namespace StoryBox.Core.Settings;

public interface ISettingsService : ISettingsReader
{
    /// <summary>Raised after settings were saved. Contains the changed keys.</summary>
    event EventHandler<SettingsChangedEventArgs>? SettingsChanged;

    /// <summary>Current values as immutable snapshot.</summary>
    SettingsSnapshot Snapshot { get; }

    /// <summary>Loads the stored values. Called once at startup.</summary>
    Task InitializeAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Validates and saves several settings at once (all or nothing).
    /// </summary>
    Task<SettingsUpdateResult> UpdateAsync(
        IReadOnlyDictionary<SettingDefinition, string> changes,
        CancellationToken cancellationToken);
}

public sealed class SettingsChangedEventArgs(IReadOnlyCollection<string> keys) : EventArgs
{
    public IReadOnlyCollection<string> Keys { get; } = keys;
}

public sealed record SettingsUpdateResult(
    IReadOnlyDictionary<string, string> FieldErrors,
    IReadOnlyList<string> GeneralErrors)
{
    public static SettingsUpdateResult Ok { get; } = new(new Dictionary<string, string>(), []);

    public bool Success => FieldErrors.Count == 0 && GeneralErrors.Count == 0;
}
