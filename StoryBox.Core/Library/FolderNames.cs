using System.Text;

namespace StoryBox.Core.Library;

/// <summary>
/// Rules for audiobook folder names. Uses the Windows set of invalid characters, so folders also
/// work for Samba clients on Windows.
/// </summary>
public static class FolderNames
{
    /// <summary>Maximum length of a folder name (characters).</summary>
    public const int MaxLength = 100;

    /// <summary>Maximum length of a file name: limit of the Linux file system (ext4), in UTF-8 bytes.</summary>
    public const int MaxFileNameBytes = 255;

    private static readonly char[] InvalidChars = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    /// <returns>An error message, or <c>null</c> if the name is valid.</returns>
    public static string? Validate(string? folderName)
    {
        if (ValidateName(folderName, "Name.Folder") is { } error)
        {
            return error;
        }

        return folderName!.Length > MaxLength
            ? CoreText.Format("Name.TooLong", CoreText.Get("Name.Folder"), MaxLength)
            : null;
    }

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

        if (System.Text.Encoding.UTF8.GetByteCount(fileName!) > MaxFileNameBytes)
        {
            return CoreText.Format("Name.FileTooLong", MaxFileNameBytes);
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
