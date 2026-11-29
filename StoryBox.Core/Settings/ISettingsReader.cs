namespace StoryBox.Core.Settings;

/// <summary>
/// Typed read access to settings. Missing values fall back to the definition's default.
/// </summary>
public interface ISettingsReader
{
    int Get(IntSetting setting);

    bool Get(BoolSetting setting);

    string Get(StringSetting setting);

    string Get(ChoiceSetting setting);
}
