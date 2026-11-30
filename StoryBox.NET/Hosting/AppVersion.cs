using System.Reflection;

namespace StoryBox.NET.Hosting;

/// <summary>
/// Version of the running application. The release workflow builds with <c>-p:Version=&lt;tag&gt;</c>; the SDK
/// appends the git commit (<c>0.3.2+2a5d7f6…</c>). Displayed as <c>0.3.2 (2a5d7f6)</c>.
/// </summary>
public static class AppVersion
{
    public static string Display { get; } = Create();

    private static string Create()
    {
        var informational = typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(informational))
        {
            return typeof(AppVersion).Assembly.GetName().Version?.ToString(3) ?? "?";
        }

        var parts = informational.Split('+', 2);
        if (parts.Length == 1 || parts[1].Length == 0)
        {
            return parts[0];
        }

        var commit = parts[1].Length > 7 ? parts[1][..7] : parts[1];
        return $"{parts[0]} ({commit})";
    }
}
