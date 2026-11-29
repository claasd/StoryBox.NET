using StoryBox.Core.Hardware;

namespace StoryBox.Hardware.Fakes;

/// <summary>
/// Simulated RFID reader. A card is "placed" or "removed" via the web UI.
/// </summary>
public sealed class FakeRfidReader : IRfidReader
{
    private volatile string? _currentUid;

    public string? CurrentUid => _currentUid;

    public void PlaceCard(string uid)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uid);
        _currentUid = uid.Trim().ToUpperInvariant();
    }

    public void RemoveCard() => _currentUid = null;

    public string? ReadCardUid() => _currentUid;
}
