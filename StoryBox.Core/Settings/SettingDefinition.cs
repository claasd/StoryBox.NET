using System.Globalization;

namespace StoryBox.Core.Settings;

public enum SettingCategory
{
    Audio,
    Playback,
    Hardware,
}

/// <summary>
/// Describes a key-value setting. New settings only need a new definition in
/// <see cref="StoryBoxSettings"/>; no schema change is required.
/// </summary>
public abstract record SettingDefinition(string Key, SettingCategory Category, string Label, string? Description)
{
    /// <summary>Default value in storage format (invariant culture).</summary>
    public abstract string DefaultValue { get; }

    /// <summary>Validates a raw value and converts it to storage format.</summary>
    public abstract bool TryNormalize(string? raw, out string normalized, out string? error);
}

public sealed record IntSetting(
    string Key,
    SettingCategory Category,
    string Label,
    int Default,
    int Min,
    int Max,
    string? Unit = null,
    string? Description = null)
    : SettingDefinition(Key, Category, Label, Description)
{
    public override string DefaultValue => Default.ToString(CultureInfo.InvariantCulture);

    public int Parse(string value) => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);

    public override bool TryNormalize(string? raw, out string normalized, out string? error)
    {
        normalized = string.Empty;
        if (!int.TryParse(raw?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            error = "Bitte eine ganze Zahl eingeben.";
            return false;
        }

        if (value < Min || value > Max)
        {
            error = $"Wert muss zwischen {Min} und {Max} liegen.";
            return false;
        }

        normalized = value.ToString(CultureInfo.InvariantCulture);
        error = null;
        return true;
    }
}

public sealed record BoolSetting(
    string Key,
    SettingCategory Category,
    string Label,
    bool Default,
    string? Description = null)
    : SettingDefinition(Key, Category, Label, Description)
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
        error = "Bitte 'true' oder 'false' angeben.";
        return false;
    }

    private static string Format(bool value) => value ? "true" : "false";
}

public sealed record StringSetting(
    string Key,
    SettingCategory Category,
    string Label,
    string Default,
    int MaxLength = 256,
    bool AllowEmpty = false,
    string? Description = null)
    : SettingDefinition(Key, Category, Label, Description)
{
    public override string DefaultValue => Default;

    public override bool TryNormalize(string? raw, out string normalized, out string? error)
    {
        normalized = raw?.Trim() ?? string.Empty;
        if (!AllowEmpty && normalized.Length == 0)
        {
            error = "Wert darf nicht leer sein.";
            return false;
        }

        if (normalized.Length > MaxLength)
        {
            error = $"Höchstens {MaxLength} Zeichen.";
            return false;
        }

        error = null;
        return true;
    }
}
