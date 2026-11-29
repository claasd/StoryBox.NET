using StoryBox.Core.Model;

namespace StoryBox.Core.Persistence;

public interface ICardRepository
{
    /// <summary>
    /// Records a scan: creates the card if unknown, updates <see cref="Card.LastSeenAt"/> otherwise.
    /// </summary>
    Task<Card> RegisterScanAsync(string uid, CancellationToken cancellationToken);

    /// <summary>All cards, most recently seen first.</summary>
    Task<IReadOnlyList<Card>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Assigns an audiobook to the card (<c>null</c> = remove assignment).</summary>
    /// <returns><c>false</c> if the card does not exist.</returns>
    Task<bool> AssignAsync(int cardId, int? audiobookId, CancellationToken cancellationToken);

    /// <returns><c>false</c> if the card does not exist.</returns>
    Task<bool> DeleteAsync(int cardId, CancellationToken cancellationToken);
}
