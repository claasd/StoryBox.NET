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
