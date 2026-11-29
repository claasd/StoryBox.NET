namespace StoryBox.Core.Library;

/// <summary>
/// Access to the audiobook folders on disk. Each direct sub folder of the library is one audiobook.
/// </summary>
public interface IAudiobookLibrary
{
    /// <summary>Names of all audiobook folders, naturally sorted.</summary>
    IReadOnlyList<string> GetFolders();

    /// <summary>Track file names of the folder, naturally sorted. Empty if the folder does not exist.</summary>
    IReadOnlyList<string> GetTracks(string folderName);

    /// <summary>Absolute path of a track.</summary>
    string GetTrackPath(string folderName, string fileName);

    /// <summary>Creates the folder (no error if it already exists).</summary>
    void CreateFolder(string folderName);

    /// <summary>Deletes the folder including all files (no error if it does not exist).</summary>
    void DeleteFolder(string folderName);
}
