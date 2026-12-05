using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Hosting.Systemd;

namespace StoryBox.NET.Hosting;

/// <summary>
/// Updates from the web UI. Checks GitHub for the latest release and requests the installation by writing the
/// release tag to <see cref="RequestPath"/>; <c>storybox-update.path</c> then runs <c>deploy/update.sh</c> as root
/// (stops StoryBox, installs the release, starts it again). Only available on an installation that has these units.
/// </summary>
public sealed class AppUpdateService(ILogger<AppUpdateService> logger)
{
    private const string LatestReleaseUrl = "https://api.github.com/repos/claasd/StoryBox.NET/releases/latest";
    private const string RequestPath = "/var/lib/storybox/update-request";
    private const string LogPath = "/var/log/storybox-update.log";
    private const string PathUnit = "/etc/systemd/system/storybox-update.path";

    // GitHub allows 60 unauthenticated requests per hour.
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);

    private static readonly HttpClient Http = CreateClient();

    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _latestTag;
    private DateTime _checkedUtc = DateTime.MinValue;

    public bool IsAvailable { get; } = SystemdHelpers.IsSystemdService() && File.Exists(PathUnit);

    /// <summary>True if the last update from the web UI failed (see <see cref="LogPath"/>).</summary>
    public bool LastUpdateFailed => ReadLastResult() == "failed";

    /// <summary>Tag of a newer release (e.g. <c>v0.4.0</c>), or <c>null</c> (none, or GitHub not reachable).</summary>
    public async Task<string?> GetAvailableUpdateAsync(CancellationToken cancellationToken)
    {
        if (!IsAvailable)
        {
            return null;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (DateTime.UtcNow - _checkedUtc > CacheDuration)
            {
                _latestTag = await FetchLatestTagAsync(cancellationToken);
                _checkedUtc = DateTime.UtcNow;
            }
        }
        finally
        {
            _lock.Release();
        }

        return _latestTag is { } tag && IsNewer(tag, AppVersion.Number) ? tag : null;
    }

    public async Task RequestUpdateAsync(string tag, CancellationToken cancellationToken)
    {
        if (!IsAvailable)
        {
            throw new InvalidOperationException("Updates from the web UI are not available on this installation.");
        }

        logger.LogInformation("Update to {Tag} requested via web UI", tag);
        await File.WriteAllTextAsync(RequestPath, tag, cancellationToken);
    }

    private async Task<string?> FetchLatestTagAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await Http.GetAsync(LatestReleaseUrl, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogDebug("Update check: GitHub returned {Status}", response.StatusCode);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return json.RootElement.TryGetProperty("tag_name", out var tag) ? tag.GetString() : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            // No internet connection: silently no update.
            logger.LogDebug(ex, "Update check failed");
            return null;
        }
    }

    /// <summary>Compares <c>vX.Y.Z</c> with the running version; pre-release suffixes are ignored.</summary>
    internal static bool IsNewer(string tag, string current) =>
        TryParse(tag, out var latest) && TryParse(current, out var running) && latest > running;

    private static bool TryParse(string value, out Version version)
    {
        var number = value.TrimStart('v', 'V').Split('-', '+')[0];
        return Version.TryParse(number, out version!);
    }

    private static string? ReadLastResult()
    {
        try
        {
            if (!File.Exists(LogPath))
            {
                return null;
            }

            var last = File.ReadLines(LogPath).LastOrDefault(l => l.StartsWith("RESULT: ", StringComparison.Ordinal));
            return last?["RESULT: ".Length..]?.Trim();
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("StoryBox.NET", AppVersion.Number));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }
}
