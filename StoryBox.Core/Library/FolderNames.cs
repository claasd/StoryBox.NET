using System.Text;

namespace StoryBox.Core.Library;

/// <summary>
/// Rules for audiobook folder names. Uses the Windows set of invalid characters, so folders also
/// work for Samba clients on Windows.
/// </summary>
public static class FolderNames
{
    public const int MaxLength = 100;

    private static readonly char[] InvalidChars = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    /// <returns>An error message, or <c>null</c> if the name is valid.</returns>
    public static string? Validate(string? folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName))
        {
            return "Ordnername fehlt.";
        }

        if (folderName.IndexOfAny(InvalidChars) >= 0 || folderName.Any(char.IsControl))
        {
            return "Ordnername enthält ungültige Zeichen (< > : \" / \\ | ? *).";
        }

        if (folderName != folderName.Trim() || folderName.EndsWith('.'))
        {
            return "Ordnername darf nicht mit Leerzeichen oder Punkt beginnen/enden.";
        }

        if (folderName.StartsWith('.'))
        {
            return "Ordnername darf nicht mit einem Punkt beginnen.";
        }

        if (folderName.Length > MaxLength)
        {
            return $"Ordnername darf höchstens {MaxLength} Zeichen lang sein.";
        }

        return null;
    }

    /// <summary>Validates a track file name (no path, valid characters, allowed extension).</summary>
    /// <returns>An error message, or <c>null</c> if the name is valid.</returns>
    public static string? ValidateFileName(string? fileName, IEnumerable<string> allowedExtensions)
    {
        if (Validate(fileName) is { } error)
        {
            return error.Replace("Ordnername", "Dateiname", StringComparison.Ordinal);
        }

        var extension = Path.GetExtension(fileName);
        if (!allowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            return $"Nur {string.Join(", ", allowedExtensions)}-Dateien sind erlaubt.";
        }

        return null;
    }

    public static void EnsureValid(string? folderName)
    {
        if (Validate(folderName) is { } error)
        {
            throw new ArgumentException(error, nameof(folderName));
        }
    }

    /// <summary>Derives a valid folder name from an audiobook name.</summary>
    public static string Suggest(string? name)
    {
        var builder = new StringBuilder();
        foreach (var c in (name ?? string.Empty).Trim())
        {
            builder.Append(Array.IndexOf(InvalidChars, c) >= 0 || char.IsControl(c) ? '_' : c);
        }

        var result = builder.ToString().Trim().Trim('.').Trim();
        return result.Length > MaxLength ? result[..MaxLength].TrimEnd() : result;
    }
}
