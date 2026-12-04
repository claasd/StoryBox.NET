namespace StoryBox.Core.Settings;

/// <summary>
/// Registry of all known settings. Labels come from the core resources (<c>Setting.{Key}</c>).
/// </summary>
public static class StoryBoxSettings
{
    // --- General ---

    /// <summary>Language of the web UI and of messages (global for all devices).</summary>
    public static readonly ChoiceSetting Language = new(
        "ui.language", SettingCategory.General, Default: "en", Options: ["en", "de"]);

    /// <summary>Name shown in the app bar, the browser tab and on the home screen.</summary>
    public static readonly StringSetting AppTitle = new(
        "ui.title", SettingCategory.General, Default: "StoryBox", MaxLength: 40);

    // --- Audio ---

    public static readonly IntSetting DefaultVolume = new(
        "audio.defaultVolume", SettingCategory.Audio, Default: 40, Min: 0, Max: 100, Unit: "%");

    public static readonly IntSetting MinVolume = new(
        "audio.minVolume", SettingCategory.Audio, Default: 0, Min: 0, Max: 100, Unit: "%");

    public static readonly IntSetting MaxVolume = new(
        "audio.maxVolume", SettingCategory.Audio, Default: 80, Min: 1, Max: 100, Unit: "%");

    public static readonly IntSetting VolumeStep = new(
        "audio.volumeStep", SettingCategory.Audio, Default: 5, Min: 1, Max: 25, Unit: "%");

    // --- Playback ---

    public static readonly IntSetting ResumeRewindSeconds = new(
        "playback.resumeRewindSeconds", SettingCategory.Playback, Default: 5, Min: 0, Max: 60, Unit: "s");

    public static readonly IntSetting SavePositionIntervalSeconds = new(
        "playback.savePositionIntervalSeconds", SettingCategory.Playback, Default: 30, Min: 5, Max: 600, Unit: "s");

    /// <summary>
    /// Jingle played when the box is ready (cards are read afterwards): "1".."9" = Jingle/jingle-N.mp3, "off" = none.
    /// </summary>
    public static readonly ChoiceSetting StartupJingle = new(
        "playback.jingle", SettingCategory.Playback, Default: "1",
        Options: ["off", "1", "2", "3", "4", "5", "6", "7", "8", "9"]);

    // --- Hardware (edited on the hardware page) ---

    public static readonly IntSetting EncoderPinA = new(
        "gpio.encoder.pinA", SettingCategory.Hardware, Default: 17, Min: 2, Max: 27);

    public static readonly IntSetting EncoderPinB = new(
        "gpio.encoder.pinB", SettingCategory.Hardware, Default: 27, Min: 2, Max: 27);

    public static readonly IntSetting RfidResetPin = new(
        "gpio.rfid.resetPin", SettingCategory.Hardware, Default: 25, Min: 2, Max: 27);

    public static readonly IntSetting RfidChipSelect = new(
        "gpio.rfid.chipSelect", SettingCategory.Hardware, Default: 0, Min: 0, Max: 1);

    /// <summary>GPIO of the status LED (lights while StoryBox is running); 0 = none.</summary>
    public static readonly IntSetting StatusLedPin = new(
        "gpio.statusLed.pin", SettingCategory.Hardware, Default: 0, Min: 0, Max: 27);

    /// <summary>Device id as reported by the player; empty = default device.</summary>
    public static readonly StringSetting AudioOutputDevice = new(
        "audio.outputDevice", SettingCategory.Hardware, Default: "", MaxLength: 512, AllowEmpty: true);

    /// <summary>Set the hardware playback volume of the selected ALSA sound card to 100 % (Linux).</summary>
    public static readonly BoolSetting HardwareVolumeFull = new(
        "audio.hardwareVolumeFull", SettingCategory.Hardware, Default: true);

    public static IReadOnlyList<SettingDefinition> All { get; } =
    [
        Language, AppTitle,
        DefaultVolume, MinVolume, MaxVolume, VolumeStep,
        ResumeRewindSeconds, SavePositionIntervalSeconds, StartupJingle,
        EncoderPinA, EncoderPinB, RfidResetPin, RfidChipSelect, StatusLedPin, AudioOutputDevice, HardwareVolumeFull,
    ];

    private static readonly Dictionary<string, SettingDefinition> ByKey =
        All.ToDictionary(s => s.Key, StringComparer.Ordinal);

    public static SettingDefinition? Find(string key) => ByKey.GetValueOrDefault(key);

    /// <summary>
    /// Validates rules spanning several settings.
    /// </summary>
    public static IReadOnlyList<string> ValidateConsistency(ISettingsReader settings)
    {
        var errors = new List<string>();

        var min = settings.Get(MinVolume);
        var max = settings.Get(MaxVolume);
        var start = settings.Get(DefaultVolume);
        if (min >= max)
        {
            errors.Add(CoreText.Get("Settings.Error.MinMax"));
        }
        else if (start < min || start > max)
        {
            errors.Add(CoreText.Get("Settings.Error.StartVolume"));
        }

        // Pin conflicts are validated by HardwareConfigurationValidator (including buttons).
        return errors;
    }
}
