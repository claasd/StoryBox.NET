using StoryBox.Core.Model;

namespace StoryBox.Core.Persistence;

/// <summary>
/// Button configuration. Pin conflicts are validated by the application, not by the database,
/// so that pins of two buttons can be swapped.
/// </summary>
public interface IButtonRepository
{
    /// <summary>All buttons, sorted by id.</summary>
    Task<IReadOnlyList<ButtonConfig>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Creates a button; <see cref="ButtonConfig.Id"/> is ignored.</summary>
    /// <returns>The button with the new id.</returns>
    Task<ButtonConfig> CreateAsync(ButtonConfig button, CancellationToken cancellationToken);

    /// <returns><c>false</c> if the button does not exist.</returns>
    Task<bool> UpdateAsync(ButtonConfig button, CancellationToken cancellationToken);

    /// <returns><c>false</c> if the button does not exist.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}
