namespace StoryBox.Core.Settings;

/// <summary>
/// Immutable view on a set of normalized setting values.
/// </summary>
public sealed class SettingsSnapshot(IReadOnlyDictionary<string, string> values) : ISettingsReader
{
    public static SettingsSnapshot Empty { get; } = new(new Dictionary<string, string>());

    public IReadOnlyDictionary<string, string> Values { get; } = values;

    public int Get(IntSetting setting) => setting.Parse(Raw(setting));

    public bool Get(BoolSetting setting) => BoolSetting.Parse(Raw(setting));

    public string Get(StringSetting setting) => Raw(setting);

    private string Raw(SettingDefinition setting) =>
        Values.TryGetValue(setting.Key, out var value) ? value : setting.DefaultValue;
}
