using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace StoryBox.Core.Library;

/// <summary>
/// Durations of the tracks, read from the file headers (ATL.NET, no decoding). Cached in memory per file and
/// read again when size or modification time change (e.g. a file replaced via the file share).
/// </summary>
public sealed class TrackDurationService(IAudiobookLibrary library, ILogger<TrackDurationService> logger)
{
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.Ordinal);

    /// <summary>Durations in the order of <paramref name="tracks"/>; <c>null</c> = could not be read.</summary>
    public Task<IReadOnlyList<TimeSpan?>> GetDurationsAsync(
        string folderName,
        IReadOnlyList<string> tracks,
        CancellationToken cancellationToken) =>
        // Off the caller's thread: reading many files from the SD card takes a moment.
        Task.Run<IReadOnlyList<TimeSpan?>>(
            () => [.. tracks.Select(track => GetDuration(folderName, track))],
            cancellationToken);

    private TimeSpan? GetDuration(string folderName, string track)
    {
        var path = track;
        try
        {
            path = library.GetTrackPath(folderName, track);
            var file = new FileInfo(path);
            if (!file.Exists)
            {
                return null;
            }

            if (_cache.TryGetValue(path, out var cached)
                && cached.Size == file.Length
                && cached.Modified == file.LastWriteTimeUtc)
            {
                return cached.Duration;
            }

            var milliseconds = new ATL.Track(path).DurationMs;
            TimeSpan? duration = milliseconds > 0 ? TimeSpan.FromMilliseconds(milliseconds) : null;
            _cache[path] = new CacheEntry(file.Length, file.LastWriteTimeUtc, duration);
            return duration;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Duration of {Path} could not be read", path);
            return null;
        }
    }

    private sealed record CacheEntry(long Size, DateTime Modified, TimeSpan? Duration);
}
