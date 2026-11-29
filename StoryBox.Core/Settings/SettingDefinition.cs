using System.Globalization;

namespace StoryBox.Core.Settings;

public enum SettingCategory
{
    General,
    Audio,
    Playback,
    Hardware,
}

/// <summary>
/// Describes a key-value setting. New settings only need a new definition in
/// <see cref="StoryBoxSettings"/> and a label in the core resources (<c>Setting.{Key}</c>).
/// </summary>
public abstract record SettingDefinition(string Key, SettingCategory Category)
{
    /// <summary>Localized label (resource <c>Setting.{Key}</c>).</summary>
    public string Label => CoreText.Get($"Setting.{Key}");

    /// <summary>Localized description (resource <c>Setting.{Key}.Description</c>), if any.</summary>
    public string? Description => CoreText.Find($"Setting.{Key}.Description");

    /// <summary>Default value in storage format (invariant culture).</summary>
    public abstract string DefaultValue { get; }

    /// <summary>Validates a raw value and converts it to storage format.</summary>
    public abstract bool TryNormalize(string? raw, out string normalized, out string? error);
}

public sealed record IntSetting(
    string Key,
    SettingCategory Category,
    int Default,
    int Min,
    int Max,
    string? Unit = null)
    : SettingDefinition(Key, Category)
{
    public override string DefaultValue => Default.ToString(CultureInfo.InvariantCulture);

    public int Parse(string value) => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);

    public override bool TryNormalize(string? raw, out string normalized, out string? error)
    {
        normalized = string.Empty;
        if (!int.TryParse(raw?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            error = CoreText.Get("Settings.Error.Integer");
            return false;
        }

        if (value < Min || value > Max)
        {
            error = CoreText.Format("Settings.Error.Range", Min, Max);
            return false;
        }

        normalized = value.ToString(CultureInfo.InvariantCulture);
        error = null;
        return true;
    }
}

public sealed record BoolSetting(string Key, SettingCategory Category, bool Default)
    : SettingDefinition(Key, Category)
{
    public override string DefaultValue => Format(Default);

    public static bool Parse(string value) => bool.Parse(value);

    public override bool TryNormalize(string? raw, out string normalized, out string? error)
    {
        if (bool.TryParse(raw?.Trim(), out var value))
        {
            normalized = Format(value);
            error = null;
            return true;
        }

        normalized = string.Empty;
        error = CoreText.Get("Settings.Error.Boolean");
        return false;
    }

    private static string Format(bool value) => value ? "true" : "false";
}

public sealed record StringSetting(
    string Key,
    SettingCategory Category,
    string Default,
    int MaxLength = 256,
    bool AllowEmpty = false)
    : SettingDefinition(Key, Category)
{
    public override string DefaultValue => Default;

    public override bool TryNormalize(string? raw, out string normalized, out string? error)
    {
        normalized = raw?.Trim() ?? string.Empty;
        if (!AllowEmpty && normalized.Length == 0)
        {
            error = CoreText.Get("Settings.Error.Empty");
            return false;
        }

        if (normalized.Length > MaxLength)
        {
            error = CoreText.Format("Settings.Error.MaxLength", MaxLength);
            return false;
        }

        error = null;
        return true;
    }
}

/// <summary>One value out of a fixed list; option labels come from <c>Setting.{Key}.{Option}</c>.</summary>
public sealed record ChoiceSetting(string Key, SettingCategory Category, string Default, IReadOnlyList<string> Options)
    : SettingDefinition(Key, Category)
{
    public override string DefaultValue => Default;

    public string OptionLabel(string option) => CoreText.Get($"Setting.{Key}.{option}");

    public override bool TryNormalize(string? raw, out string normalized, out string? error)
    {
        normalized = raw?.Trim() ?? string.Empty;
        if (Options.Contains(normalized, StringComparer.Ordinal))
        {
            error = null;
            return true;
        }

        error = CoreText.Get("Settings.Error.Choice");
        return false;
    }
}
