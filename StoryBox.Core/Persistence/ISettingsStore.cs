namespace StoryBox.Core.Persistence;

/// <summary>
/// Raw key-value storage for settings. Values are invariant-culture strings.
/// </summary>
public interface ISettingsStore
{
    Task<IReadOnlyDictionary<string, string>> LoadAllAsync(CancellationToken cancellationToken);

    /// <summary>Inserts or replaces the given values atomically.</summary>
    Task SaveAsync(IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken);
}
