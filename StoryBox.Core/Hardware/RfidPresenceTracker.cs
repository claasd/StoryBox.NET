using StoryBox.Core.Commands;

namespace StoryBox.Core.Hardware;

/// <summary>
/// Turns periodic RFID reads into <see cref="CardPlaced"/>/<see cref="CardRemoved"/> commands.
/// A card counts as removed only after <paramref name="removalThreshold"/> consecutive empty reads,
/// because the MFRC522 occasionally misses a card that is still present.
/// </summary>
public sealed class RfidPresenceTracker(int removalThreshold)
{
    private string? _currentUid;
    private int _misses;

    /// <param name="uid">Result of a read; <c>null</c> = no card.</param>
    /// <returns>A command if the presence changed, otherwise <c>null</c>.</returns>
    public StoryBoxCommand? Update(string? uid)
    {
        if (uid is null)
        {
            if (_currentUid is null || ++_misses < removalThreshold)
            {
                return null;
            }

            _currentUid = null;
            _misses = 0;
            return new CardRemoved();
        }

        _misses = 0;
        if (uid == _currentUid)
        {
            return null;
        }

        // Also covers a direct card swap: the controller saves the previous audiobook.
        _currentUid = uid;
        return new CardPlaced(uid);
    }
}
