using System.Globalization;

namespace StoryBox.Data;

/// <summary>Conversions between model types and the SQLite storage format.</summary>
internal static class SqliteFormat
{
    public static string ToText(DateTimeOffset value) =>
        value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    public static DateTimeOffset ToDateTimeOffset(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    public static long ToMilliseconds(TimeSpan value) => (long)value.TotalMilliseconds;

    public static TimeSpan ToTimeSpan(long milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    public static string? ToText<TEnum>(TEnum? value)
        where TEnum : struct, Enum => value?.ToString();

    /// <summary>Unknown names (e.g. from a newer version) are treated as "not set".</summary>
    public static TEnum? ToEnum<TEnum>(string? value)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, ignoreCase: false, out var result) && Enum.IsDefined(result) ? result : null;
}
