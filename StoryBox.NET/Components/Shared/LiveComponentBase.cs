using Microsoft.AspNetCore.Components;

namespace StoryBox.NET.Components.Shared;

/// <summary>
/// Base for components that react to service events (raised on arbitrary threads).
/// Subscriptions are removed automatically when the component is disposed.
/// </summary>
public abstract class LiveComponentBase : ComponentBase, IDisposable
{
    private readonly List<Action> _unsubscriptions = [];
    private Timer? _timer;

    /// <summary>Registers a subscription; <paramref name="unsubscribe"/> runs on dispose.</summary>
    protected void Subscribe(Action subscribe, Action unsubscribe)
    {
        subscribe();
        _unsubscriptions.Add(unsubscribe);
    }

    /// <summary>Re-renders the component (thread-safe).</summary>
    protected void Refresh() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Re-renders periodically, e.g. for a running playback position.</summary>
    protected void RefreshEvery(TimeSpan interval)
    {
        _timer?.Dispose();
        _timer = new Timer(_ => Refresh(), null, interval, interval);
    }

    public void Dispose()
    {
        _timer?.Dispose();
        foreach (var unsubscribe in _unsubscriptions)
        {
            unsubscribe();
        }

        _unsubscriptions.Clear();
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
    }
}
