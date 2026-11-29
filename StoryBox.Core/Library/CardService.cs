using StoryBox.Core.Commands;
using StoryBox.Core.Model;
using StoryBox.Core.Persistence;
using StoryBox.Core.Playback;

namespace StoryBox.Core.Library;

public sealed class CardService(ICardRepository cards, IPlayerStateProvider playerState, ICommandQueue queue)
{
    public Task<IReadOnlyList<Card>> GetAllAsync(CancellationToken cancellationToken) =>
        cards.GetAllAsync(cancellationToken);

    /// <summary>
    /// Assigns an audiobook. If the card is lying on the reader without playing, playback starts immediately.
    /// </summary>
    public async Task AssignAsync(Card card, int? audiobookId, CancellationToken cancellationToken)
    {
        await cards.AssignAsync(card.Id, audiobookId, cancellationToken);

        var state = playerState.Current;
        if (audiobookId is not null
            && state.CardPresent
            && state.CardUid == card.Uid
            && state.Status is PlaybackStatus.CardNotAssigned or PlaybackStatus.NoTracks or PlaybackStatus.Idle)
        {
            queue.TryEnqueue(new CardPlaced(card.Uid));
        }
    }

    public Task DeleteAsync(int cardId, CancellationToken cancellationToken) =>
        cards.DeleteAsync(cardId, cancellationToken);
}
