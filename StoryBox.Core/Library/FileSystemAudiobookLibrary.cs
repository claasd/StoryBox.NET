using Microsoft.Extensions.Options;

namespace StoryBox.Core.Library;

public sealed class FileSystemAudiobookLibrary(IOptions<LibraryOptions> options) : IAudiobookLibrary
{
    private readonly string _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.Value.Path));
    private readonly HashSet<string> _extensions = new(options.Value.Extensions, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> GetFolders()
    {
        if (!Directory.Exists(_root))
        {
            return [];
        }

        return Directory.EnumerateDirectories(_root)
            .Select(d => Path.GetFileName(d))
            .Where(name => !name.StartsWith('.'))
            .Order(NaturalStringComparer.Instance)
            .ToList();
    }

    public IReadOnlyList<string> GetTracks(string folderName)
    {
        var folder = GetFolderPath(folderName);
        if (!Directory.Exists(folder))
        {
            return [];
        }

        return Directory.EnumerateFiles(folder)
            .Where(f => _extensions.Contains(Path.GetExtension(f)))
            .Select(f => Path.GetFileName(f))
            .Order(NaturalStringComparer.Instance)
            .ToList();
    }

    public string GetTrackPath(string folderName, string fileName)
    {
        if (fileName.Length == 0 || Path.GetFileName(fileName) != fileName)
        {
            throw new ArgumentException($"Invalid file name '{fileName}'.", nameof(fileName));
        }

        return Path.Combine(GetFolderPath(folderName), fileName);
    }

    public void CreateFolder(string folderName)
    {
        FolderNames.EnsureValid(folderName);
        Directory.CreateDirectory(GetFolderPath(folderName));
    }

    public void DeleteFolder(string folderName)
    {
        var path = GetFolderPath(folderName);
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    public async Task SaveTrackAsync(
        string folderName,
        string fileName,
        Stream content,
        long? length,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        if (FolderNames.ValidateFileName(fileName, _extensions) is { } nameError)
        {
            throw new TrackUploadException(TrackUploadError.InvalidName, nameError);
        }

        var maxBytes = (long)options.Value.MaxUploadMb * 1024 * 1024;
        if (length > maxBytes)
        {
            throw TooLarge();
        }

        var folder = GetFolderPath(folderName);
        Directory.CreateDirectory(folder);

        var target = Path.Combine(folder, fileName);
        if (!overwrite && File.Exists(target))
        {
            throw new TrackUploadException(TrackUploadError.AlreadyExists, CoreText.Format("Upload.Exists", fileName));
        }

        if (length is { } expected && new DriveInfo(folder).AvailableFreeSpace < expected + FreeSpaceReserveBytes)
        {
            throw DiskFull(null);
        }

        // Hidden and without track extension, so it never shows up as a track. Short name, so long file names
        // (up to the file system limit) still fit.
        var temp = Path.Combine(folder, $".upload-{Guid.NewGuid():N}.part");
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                    {
                        throw TooLarge();
                    }

                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            File.Move(temp, target, overwrite);
        }
        catch (IOException ex) when (IsDiskFull(ex))
        {
            throw DiskFull(ex);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }

        TrackUploadException TooLarge() =>
            new(TrackUploadError.TooLarge, CoreText.Format("Upload.TooLarge", fileName, options.Value.MaxUploadMb));
    }

    private const long FreeSpaceReserveBytes = 50L * 1024 * 1024;

    private static TrackUploadException DiskFull(Exception? inner) =>
        new(TrackUploadError.DiskFull, CoreText.Get("Upload.DiskFull"), inner);

    // ERROR_DISK_FULL / ERROR_HANDLE_DISK_FULL on Windows, ENOSPC on Linux.
    private static bool IsDiskFull(IOException ex) => (ex.HResult & 0xFFFF) is 0x70 or 0x27 or 28;

    /// <summary>Resolves the folder and ensures it is a direct child of the library root.</summary>
    private string GetFolderPath(string folderName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderName);

        var path = Path.GetFullPath(Path.Combine(_root, folderName));
        var parent = Path.GetDirectoryName(path);
        if (!string.Equals(parent, _root, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Folder '{folderName}' is outside the library.", nameof(folderName));
        }

        return path;
    }
}
