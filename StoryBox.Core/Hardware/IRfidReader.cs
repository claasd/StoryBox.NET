namespace StoryBox.Core.Hardware;

/// <summary>
/// Low-level access to an RFID reader. Polling and removal detection are handled by the caller.
/// </summary>
public interface IRfidReader
{
    /// <summary>
    /// Reads the UID of the card currently in the field.
    /// </summary>
    /// <returns>The UID as upper-case hex string, or <c>null</c> if no card is present.</returns>
    string? ReadCardUid();
}
