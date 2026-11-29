using StoryBox.Core.Settings;

namespace StoryBox.NET.Api;

public static class ManifestEndpoint
{
    /// <summary>
    /// PWA manifest with the configured app name (<see cref="StoryBoxSettings.AppTitle"/>), used as name on the
    /// home screen. Phones only pick up a changed name when the app is added to the home screen again.
    /// </summary>
    public static IEndpointRouteBuilder MapManifestEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/manifest.webmanifest", (ISettingsReader settings) =>
        {
            var title = settings.Get(StoryBoxSettings.AppTitle);
            var manifest = new
            {
                name = title,
                short_name = title,
                lang = settings.Get(StoryBoxSettings.Language),
                start_url = "/",
                display = "standalone",
                background_color = "#ffffff",
                theme_color = "#594AE2",
                icons = new[] { new { src = "icon.svg", sizes = "any", type = "image/svg+xml", purpose = "any" } },
            };
            return Results.Json(manifest, contentType: "application/manifest+json");
        });
        return endpoints;
    }
}
