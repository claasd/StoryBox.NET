namespace StoryBox.Core.Library;

/// <summary>
/// Short display names for tracks: without extension and without the prefix that all tracks of an
/// audiobook share (e.g. "Title [ID] - 001 - Chapter 1.mp3" → "001 - Chapter 1").
/// </summary>
public static class TrackNames
{
    /// <summary>The common prefix is only cut directly after one of these characters (plus spaces).</summary>
    private static readonly char[] Separators = ['-', '_', '.', ']', ')'];

    public static IReadOnlyList<string> ToDisplayNames(IReadOnlyList<string> fileNames)
    {
        var names = fileNames.Select(Path.GetFileNameWithoutExtension).Select(n => n ?? string.Empty).ToArray();
        if (names.Length < 2)
        {
            return names;
        }

        // Cut back to a word boundary, so "Kapitel 1" / "Kapitel 10" do not become "1" / "10".
        var cut = CommonPrefixLength(names);
        while (cut > 0 && Array.IndexOf(Separators, names[0][cut - 1]) < 0)
        {
            cut--;
        }

        if (cut == 0)
        {
            return names;
        }

        var shortened = names.Select(n => n[cut..].TrimStart(' ', '-', '_', '.')).ToArray();
        return shortened.Any(s => s.Length == 0) ? names : shortened;
    }

    private static int CommonPrefixLength(string[] names)
    {
        var length = names.Min(n => n.Length);
        for (var i = 0; i < length; i++)
        {
            var c = names[0][i];
            if (names.Any(n => n[i] != c))
            {
                return i;
            }
        }

        return length;
    }
}
