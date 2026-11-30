namespace StoryBox.Core.Hardware;

/// <summary>
/// Delays reading cards until the box is ready (e.g. after the startup jingle). Open by default; a component
/// that needs the delay calls <see cref="Hold"/> in its constructor (before the hosted services start) and
/// <see cref="Open"/> when done.
/// </summary>
public sealed class StartupGate
{
    private volatile TaskCompletionSource _ready = CreateOpen();

    public bool IsOpen => _ready.Task.IsCompleted;

    public void Hold() => _ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Open() => _ready.TrySetResult();

    public Task WaitAsync(CancellationToken cancellationToken) => _ready.Task.WaitAsync(cancellationToken);

    private static TaskCompletionSource CreateOpen()
    {
        var open = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        open.SetResult();
        return open;
    }
}
