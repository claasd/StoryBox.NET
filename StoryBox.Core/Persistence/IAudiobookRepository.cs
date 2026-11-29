using StoryBox.Core.Model;

namespace StoryBox.Core.Persistence;

public interface IAudiobookRepository
{
    Task<Audiobook?> GetByIdAsync(int id, CancellationToken cancellationToken);
}
