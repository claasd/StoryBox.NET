namespace StoryBox.Core.Commands;

/// <summary>
/// FIFO queue for commands. Many writers, exactly one reader (<see cref="CommandProcessor"/>).
/// </summary>
public interface ICommandQueue
{
    /// <summary>Adds a command. Thread-safe, never blocks.</summary>
    /// <returns><c>false</c> if the queue has been completed.</returns>
    bool TryEnqueue(StoryBoxCommand command);

    /// <summary>Reads all commands in order. Must only be called by a single consumer.</summary>
    IAsyncEnumerable<StoryBoxCommand> ReadAllAsync(CancellationToken cancellationToken);
}
