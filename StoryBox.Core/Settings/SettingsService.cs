using Microsoft.Extensions.Logging;
using StoryBox.Core.Persistence;

namespace StoryBox.Core.Settings;

/// <summary>
/// Caches settings in memory and persists changes via <see cref="ISettingsStore"/>.
/// Reads are lock-free (immutable snapshot), writes are serialized.
/// </summary>
public sealed class SettingsService(ISettingsStore store, ILogger<SettingsService> logger) : ISettingsService, IDisposable
{
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private volatile SettingsSnapshot _snapshot = SettingsSnapshot.Empty;

    public event EventHandler<SettingsChangedEventArgs>? SettingsChanged;

    public SettingsSnapshot Snapshot => _snapshot;

    public int Get(IntSetting setting) => _snapshot.Get(setting);

    public bool Get(BoolSetting setting) => _snapshot.Get(setting);

    public string Get(StringSetting setting) => _snapshot.Get(setting);

    public string Get(ChoiceSetting setting) => _snapshot.Get(setting);

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        var stored = await store.LoadAllAsync(cancellationToken);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, raw) in stored)
        {
            var definition = StoryBoxSettings.Find(key);
            if (definition is null)
            {
                logger.LogDebug("Ignoring unknown setting {Key}", key);
            }
            else if (definition.TryNormalize(raw, out var normalized, out var error))
            {
                values[key] = normalized;
            }
            else
            {
                logger.LogWarning("Invalid stored value for {Key} ('{Value}'): {Error}. Using default.", key, raw, error);
            }
        }

        var snapshot = new SettingsSnapshot(values);
        foreach (var error in StoryBoxSettings.ValidateConsistency(snapshot))
        {
            logger.LogWarning("Inconsistent settings: {Error}", error);
        }

        _snapshot = snapshot;
    }

    public async Task<SettingsUpdateResult> UpdateAsync(
        IReadOnlyDictionary<SettingDefinition, string> changes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (changes.Count == 0)
        {
            return SettingsUpdateResult.Ok;
        }

        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            var fieldErrors = new Dictionary<string, string>(StringComparer.Ordinal);
            var normalizedChanges = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var (definition, raw) in changes)
            {
                if (definition.TryNormalize(raw, out var normalized, out var error))
                {
                    normalizedChanges[definition.Key] = normalized;
                }
                else
                {
                    fieldErrors[definition.Key] = error ?? CoreText.Get("Settings.Error.Invalid");
                }
            }

            if (fieldErrors.Count > 0)
            {
                return new SettingsUpdateResult(fieldErrors, []);
            }

            var candidateValues = new Dictionary<string, string>(_snapshot.Values, StringComparer.Ordinal);
            foreach (var (key, value) in normalizedChanges)
            {
                candidateValues[key] = value;
            }

            var candidate = new SettingsSnapshot(candidateValues);
            var generalErrors = StoryBoxSettings.ValidateConsistency(candidate);
            if (generalErrors.Count > 0)
            {
                return new SettingsUpdateResult(fieldErrors, generalErrors);
            }

            await store.SaveAsync(normalizedChanges, cancellationToken);
            _snapshot = candidate;
        }
        finally
        {
            _writeLock.Release();
        }

        SettingsChanged?.Invoke(this, new SettingsChangedEventArgs([.. changes.Keys.Select(k => k.Key)]));
        return SettingsUpdateResult.Ok;
    }

    public void Dispose() => _writeLock.Dispose();
}
