namespace StoryBox.Core.Model;

/// <summary>
/// Saved position of an audiobook. The track is stored by file name (not index),
/// so the position stays valid when files are added.
/// </summary>
public sealed record PlaybackState(
    int AudiobookId,
    string CurrentFile,
    TimeSpan Position,
    bool IsCompleted,
    DateTimeOffset UpdatedAt);
