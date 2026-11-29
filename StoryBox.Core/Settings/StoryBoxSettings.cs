namespace StoryBox.Core.Settings;

/// <summary>
/// Registry of all known settings.
/// </summary>
public static class StoryBoxSettings
{
    // --- Audio ---

    public static readonly IntSetting DefaultVolume = new(
        "audio.defaultVolume", SettingCategory.Audio, "Start-Lautstärke", Default: 40, Min: 0, Max: 100, Unit: "%");

    public static readonly IntSetting MinVolume = new(
        "audio.minVolume", SettingCategory.Audio, "Minimale Lautstärke", Default: 0, Min: 0, Max: 100, Unit: "%");

    public static readonly IntSetting MaxVolume = new(
        "audio.maxVolume", SettingCategory.Audio, "Maximale Lautstärke", Default: 80, Min: 1, Max: 100, Unit: "%");

    public static readonly IntSetting VolumeStep = new(
        "audio.volumeStep", SettingCategory.Audio, "Lautstärke-Schritt", Default: 5, Min: 1, Max: 25, Unit: "%",
        Description: "Änderung pro Rastung des Drehgebers.");

    // --- Playback ---

    public static readonly IntSetting ResumeRewindSeconds = new(
        "playback.resumeRewindSeconds", SettingCategory.Playback, "Rücksprung beim Fortsetzen",
        Default: 5, Min: 0, Max: 60, Unit: "s");

    public static readonly IntSetting SavePositionIntervalSeconds = new(
        "playback.savePositionIntervalSeconds", SettingCategory.Playback, "Position speichern alle",
        Default: 30, Min: 5, Max: 600, Unit: "s");

    // --- Hardware (edited on the hardware page) ---

    public static readonly IntSetting EncoderPinA = new(
        "gpio.encoder.pinA", SettingCategory.Hardware, "Drehgeber Pin A", Default: 17, Min: 2, Max: 27);

    public static readonly IntSetting EncoderPinB = new(
        "gpio.encoder.pinB", SettingCategory.Hardware, "Drehgeber Pin B", Default: 27, Min: 2, Max: 27);

    public static readonly IntSetting RfidResetPin = new(
        "gpio.rfid.resetPin", SettingCategory.Hardware, "RFID Reset-Pin", Default: 25, Min: 2, Max: 27);

    public static readonly IntSetting RfidChipSelect = new(
        "gpio.rfid.chipSelect", SettingCategory.Hardware, "RFID Chip-Select (CE)", Default: 0, Min: 0, Max: 1);

    /// <summary>Device id as reported by the player; empty = default device.</summary>
    public static readonly StringSetting AudioOutputDevice = new(
        "audio.outputDevice", SettingCategory.Hardware, "Audio-Ausgabegerät", Default: "", MaxLength: 512, AllowEmpty: true);

    public static IReadOnlyList<SettingDefinition> All { get; } =
    [
        DefaultVolume, MinVolume, MaxVolume, VolumeStep,
        ResumeRewindSeconds, SavePositionIntervalSeconds,
        EncoderPinA, EncoderPinB, RfidResetPin, RfidChipSelect, AudioOutputDevice,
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
            errors.Add("Minimale Lautstärke muss kleiner als die maximale sein.");
        }
        else if (start < min || start > max)
        {
            errors.Add("Start-Lautstärke muss zwischen minimaler und maximaler Lautstärke liegen.");
        }

        // Pin conflicts are validated by HardwareConfigurationValidator (including buttons).
        return errors;
    }
}
