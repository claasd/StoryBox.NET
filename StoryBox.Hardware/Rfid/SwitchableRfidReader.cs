using StoryBox.Core.Hardware;

namespace StoryBox.Hardware.Rfid;

/// <summary>
/// Stable <see cref="IRfidReader"/> for the RFID monitor; the actual reader can be replaced at runtime.
/// Without a reader no card is reported.
/// </summary>
internal sealed class SwitchableRfidReader : IRfidReader
{
    private readonly Lock _gate = new();
    private IRfidReader? _current;

    public string? ReadCardUid()
    {
        lock (_gate)
        {
            return _current?.ReadCardUid();
        }
    }

    /// <summary>Replaces the reader and returns the previous one (to be disposed by the caller).</summary>
    public IRfidReader? Replace(IRfidReader? reader)
    {
        lock (_gate)
        {
            var previous = _current;
            _current = reader;
            return previous;
        }
    }
}
