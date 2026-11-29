using System.Threading.Channels;

namespace StoryBox.Core.Commands;

/// <summary>
/// <see cref="ICommandQueue"/> based on an unbounded <see cref="Channel{T}"/>.
/// </summary>
public sealed class CommandQueue : ICommandQueue
{
    private readonly Channel<StoryBoxCommand> _channel = Channel.CreateUnbounded<StoryBoxCommand>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public bool TryEnqueue(StoryBoxCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return _channel.Writer.TryWrite(command);
    }

    public IAsyncEnumerable<StoryBoxCommand> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
