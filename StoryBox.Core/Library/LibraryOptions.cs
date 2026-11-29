namespace StoryBox.Core.Library;

public sealed class LibraryOptions
{
    public const string SectionName = "Library";

    /// <summary>Root folder containing one sub folder per audiobook.</summary>
    public string Path { get; set; } = "audiobooks";

    /// <summary>File extensions treated as tracks.</summary>
    public string[] Extensions { get; set; } = [".mp3"];
}
