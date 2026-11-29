namespace StoryBox.Core.Input;

/// <summary>
/// Action that can be assigned to a button. Stored by name in the database; do not rename members.
/// </summary>
public enum ButtonAction
{
    Play,
    Pause,
    PlayPause,
    Seek,
    NextTrack,
    PrevTrack,
    RestartTrack,
    RestartBook,
    VolumeUp,
    VolumeDown,
}
