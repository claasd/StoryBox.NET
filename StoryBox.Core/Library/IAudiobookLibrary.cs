namespace StoryBox.Core.Library;

/// <summary>
/// Access to the audiobook folders on disk.
/// </summary>
public interface IAudiobookLibrary
{
    /// <summary>Track file names of the folder, naturally sorted. Empty if the folder does not exist.</summary>
    IReadOnlyList<string> GetTracks(string folderName);

    /// <summary>Absolute path of a track.</summary>
    string GetTrackPath(string folderName, string fileName);
}
