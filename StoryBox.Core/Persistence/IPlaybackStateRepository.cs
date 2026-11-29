using StoryBox.Core.Model;

namespace StoryBox.Core.Persistence;

public interface IPlaybackStateRepository
{
    Task<PlaybackState?> GetAsync(int audiobookId, CancellationToken cancellationToken);

    /// <summary>Inserts or replaces the state of the audiobook.</summary>
    Task SaveAsync(PlaybackState state, CancellationToken cancellationToken);

    /// <summary>Removes the saved state; the audiobook starts from the beginning next time.</summary>
    Task ResetAsync(int audiobookId, CancellationToken cancellationToken);
}
