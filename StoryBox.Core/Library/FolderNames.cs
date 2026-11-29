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
    public static string? Validate(string? folderName) => ValidateName(folderName, "Name.Folder");

    private static string? ValidateName(string? name, string subjectKey)
    {
        var subject = CoreText.Get(subjectKey);
        if (string.IsNullOrWhiteSpace(name))
        {
            return CoreText.Format("Name.Missing", subject);
        }

        if (name.IndexOfAny(InvalidChars) >= 0 || name.Any(char.IsControl))
        {
            return CoreText.Format("Name.InvalidChars", subject);
        }

        if (name != name.Trim() || name.EndsWith('.'))
        {
            return CoreText.Format("Name.Edges", subject);
        }

        if (name.StartsWith('.'))
        {
            return CoreText.Format("Name.LeadingDot", subject);
        }

        if (name.Length > MaxLength)
        {
            return CoreText.Format("Name.TooLong", subject, MaxLength);
        }

        return null;
    }

    /// <summary>Validates a track file name (no path, valid characters, allowed extension).</summary>
    /// <returns>An error message, or <c>null</c> if the name is valid.</returns>
    public static string? ValidateFileName(string? fileName, IEnumerable<string> allowedExtensions)
    {
        if (ValidateName(fileName, "Name.File") is { } error)
        {
            return error;
        }

        var extension = Path.GetExtension(fileName);
        if (!allowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            return CoreText.Format("Name.Extension", string.Join(", ", allowedExtensions));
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
