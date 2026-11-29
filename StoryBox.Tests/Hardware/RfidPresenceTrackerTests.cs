using StoryBox.Core.Commands;
using StoryBox.Core.Hardware;

namespace StoryBox.Tests.Hardware;

public class RfidPresenceTrackerTests
{
    private readonly RfidPresenceTracker _tracker = new(removalThreshold: 3);

    [Fact]
    public void FirstRead_ReportsCardPlaced_ThenNothingWhileCardStays()
    {
        Assert.Equal(new CardPlaced("A"), _tracker.Update("A"));
        Assert.Null(_tracker.Update("A"));
    }

    [Fact]
    public void CardRemoved_OnlyAfterThresholdOfMisses()
    {
        _tracker.Update("A");

        Assert.Null(_tracker.Update(null));
        Assert.Null(_tracker.Update(null));
        Assert.Equal(new CardRemoved(), _tracker.Update(null));
        Assert.Null(_tracker.Update(null));
    }

    [Fact]
    public void SingleMissedRead_DoesNotRemoveCard()
    {
        _tracker.Update("A");
        _tracker.Update(null);
        _tracker.Update(null);

        Assert.Null(_tracker.Update("A"));
        Assert.Null(_tracker.Update(null));
        Assert.Null(_tracker.Update(null));
    }

    [Fact]
    public void CardSwap_ReportsNewCardPlaced() =>
        Assert.Equal(new CardPlaced("B"), Sequence("A", "B"));

    [Fact]
    public void NoCard_ReportsNothing() =>
        Assert.Null(_tracker.Update(null));

    private StoryBoxCommand? Sequence(params string?[] reads)
    {
        StoryBoxCommand? last = null;
        foreach (var read in reads)
        {
            last = _tracker.Update(read);
        }

        return last;
    }
}
