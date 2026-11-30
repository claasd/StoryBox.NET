using StoryBox.Core.Settings;

namespace StoryBox.NET.Api;

public static class JingleEndpoint
{
    /// <summary>
    /// <c>GET /jingles/{id}</c> – delivers <c>Jingle/jingle-{id}.mp3</c> from the application folder, so the
    /// settings page can play a preview in the browser. Only the ids of <see cref="StoryBoxSettings.StartupJingle"/>.
    /// </summary>
    public static IEndpointRouteBuilder MapJingleEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/jingles/{id}", (string id) =>
        {
            if (id == "off" || !StoryBoxSettings.StartupJingle.Options.Contains(id, StringComparer.Ordinal))
            {
                return Results.NotFound();
            }

            var path = Path.Combine(AppContext.BaseDirectory, "Jingle", $"jingle-{id}.mp3");
            return File.Exists(path) ? Results.File(path, "audio/mpeg") : Results.NotFound();
        });
        return endpoints;
    }
}
