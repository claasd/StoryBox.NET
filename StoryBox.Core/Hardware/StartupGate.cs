namespace StoryBox.Core.Hardware;

/// <summary>
/// Delays reading cards until the box is ready (e.g. after the startup jingle). Open by default; a component
/// that needs the delay calls <see cref="Hold"/> in its constructor (before the hosted services start) and
/// <see cref="Open"/> when done. <see cref="Started"/> completes earlier, as soon as the jingle starts playing
/// (status LED).
/// </summary>
public sealed class StartupGate
{
    private volatile TaskCompletionSource _started = CreateCompleted();
    private volatile TaskCompletionSource _ready = CreateCompleted();

    public bool IsOpen => _ready.Task.IsCompleted;

    /// <summary>Completes when the box has started (jingle playing) or is ready.</summary>
    public Task Started => _started.Task;

    public void Hold()
    {
        _started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void MarkStarted() => _started.TrySetResult();

    public void Open()
    {
        _started.TrySetResult();
        _ready.TrySetResult();
    }

    public Task WaitAsync(CancellationToken cancellationToken) => _ready.Task.WaitAsync(cancellationToken);

    private static TaskCompletionSource CreateCompleted()
    {
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        completed.SetResult();
        return completed;
    }
}
