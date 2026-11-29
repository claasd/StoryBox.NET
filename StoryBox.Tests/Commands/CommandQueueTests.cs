using StoryBox.Core.Commands;

namespace StoryBox.Tests.Commands;

public class CommandQueueTests
{
    [Fact]
    public async Task Commands_FromSeveralThreads_AreReadCompletely_AndInOrderPerWriter()
    {
        const int perWriter = 1000;
        var queue = new CommandQueue();

        await Task.WhenAll(
            Task.Run(() => Write(queue, sign: 1)),
            Task.Run(() => Write(queue, sign: -1)));

        var received = new List<Seek>();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await foreach (var command in queue.ReadAllAsync(cts.Token))
        {
            received.Add((Seek)command);
            if (received.Count == 2 * perWriter)
            {
                break;
            }
        }

        Assert.Equal(Enumerable.Range(1, perWriter), received.Where(s => s.Seconds > 0).Select(s => s.Seconds));
        Assert.Equal(Enumerable.Range(1, perWriter), received.Where(s => s.Seconds < 0).Select(s => -s.Seconds));

        static void Write(CommandQueue queue, int sign)
        {
            for (var i = 1; i <= perWriter; i++)
            {
                queue.TryEnqueue(new Seek(sign * i));
            }
        }
    }
}
