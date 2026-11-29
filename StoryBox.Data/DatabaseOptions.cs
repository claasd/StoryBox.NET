namespace StoryBox.Data;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Path of the SQLite file. Relative paths are resolved against the content root.</summary>
    public string Path { get; set; } = "data/storybox.db";
}
