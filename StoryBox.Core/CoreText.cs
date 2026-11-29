using System.Globalization;
using System.Resources;

namespace StoryBox.Core;

/// <summary>
/// Localized texts of the core (<c>Resources/CoreResources.resx</c>, German in <c>.de.resx</c>).
/// Uses the current UI culture, which follows the <c>ui.language</c> setting.
/// </summary>
public static class CoreText
{
    private static readonly ResourceManager Resources =
        new("StoryBox.Core.Resources.CoreResources", typeof(CoreText).Assembly);

    /// <summary>Text for the key; the key itself if it does not exist.</summary>
    public static string Get(string key) => Find(key) ?? key;

    /// <summary>Text for the key, or <c>null</c> if it does not exist.</summary>
    public static string? Find(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture);

    public static string Format(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);
}
