using StoryBox.Core.Model;

namespace StoryBox.Core.Persistence;

public interface ICardRepository
{
    /// <summary>
    /// Records a scan: creates the card if unknown, updates <see cref="Card.LastSeenAt"/> otherwise.
    /// </summary>
    Task<Card> RegisterScanAsync(string uid, CancellationToken cancellationToken);
}
