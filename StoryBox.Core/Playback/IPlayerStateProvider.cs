namespace StoryBox.Core.Playback;

public interface IPlayerStateProvider
{
    /// <summary>Raised after every state change. May be raised on any thread.</summary>
    event EventHandler<PlayerState>? StateChanged;

    PlayerState Current { get; }

    /// <summary>Position in the current track.</summary>
    TimeSpan Position { get; }
}
