using StoryBox.Core.Model;

namespace StoryBox.Core.Persistence;

public interface IAudiobookRepository
{
    Task<Audiobook?> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>Folder names are compared case-insensitively.</summary>
    Task<Audiobook?> GetByFolderNameAsync(string folderName, CancellationToken cancellationToken);

    /// <summary>All audiobooks, sorted by name.</summary>
    Task<IReadOnlyList<Audiobook>> GetAllAsync(CancellationToken cancellationToken);

    /// <exception cref="InvalidOperationException">An audiobook with this folder already exists.</exception>
    Task<Audiobook> CreateAsync(string name, string folderName, CancellationToken cancellationToken);

    /// <returns><c>false</c> if the audiobook does not exist.</returns>
    Task<bool> RenameAsync(int id, string name, CancellationToken cancellationToken);

    /// <summary>Deletes the audiobook and its playback state; assigned cards become unassigned.</summary>
    /// <returns><c>false</c> if the audiobook does not exist.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}
