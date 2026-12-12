using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace StoryBox.Core.Library;

/// <param name="TotalBytes">Size of the partition holding the library.</param>
/// <param name="FreeBytes">Space available for uploads.</param>
public sealed record StorageInfo(long TotalBytes, long FreeBytes);

/// <summary>Free space of the partition with the audiobooks and size of the audiobook folders.</summary>
public sealed class LibraryStorageService(IOptions<LibraryOptions> options, ILogger<LibraryStorageService> logger)
{
    private readonly string _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.Value.Path));

    /// <returns><c>null</c> if the information is not available.</returns>
    public StorageInfo? GetStorage()
    {
        try
        {
            var path = Directory.Exists(_root) ? _root : Path.GetDirectoryName(_root) ?? _root;
            var drive = new DriveInfo(path);
            return new StorageInfo(drive.TotalSize, drive.AvailableFreeSpace);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            logger.LogDebug(ex, "Free space of {Path} could not be read", _root);
            return null;
        }
    }

    /// <summary>Total size of all files in the audiobook folder (0 if it does not exist).</summary>
    public Task<long> GetFolderSizeAsync(string folderName, CancellationToken cancellationToken) =>
        Task.Run(() => GetFolderSize(folderName), cancellationToken);

    private long GetFolderSize(string folderName)
    {
        try
        {
            var folder = new DirectoryInfo(Path.Combine(_root, folderName));
            return folder.Exists
                ? folder.EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length)
                : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(ex, "Size of {Folder} could not be read", folderName);
            return 0;
        }
    }
}
