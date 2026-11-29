namespace StoryBox.Core.Commands;

public static class CommandQueueExtensions
{
    /// <summary>Enqueues the command and waits until it has been processed.</summary>
    public static async Task EnqueueAndWaitAsync(
        this ICommandQueue queue,
        StoryBoxCommand command,
        CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!queue.TryEnqueue(command with { Completion = completion }))
        {
            throw new InvalidOperationException("The command queue is closed.");
        }

        await completion.Task.WaitAsync(cancellationToken);
    }
}
