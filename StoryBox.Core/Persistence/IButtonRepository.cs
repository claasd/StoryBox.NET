using StoryBox.Core.Model;

namespace StoryBox.Core.Persistence;

public interface IButtonRepository
{
    Task<IReadOnlyList<ButtonConfig>> GetAllAsync(CancellationToken cancellationToken);
}
