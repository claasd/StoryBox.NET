using Microsoft.Extensions.Hosting;
using StoryBox.Core.Commands;
using StoryBox.Core.Settings;

namespace StoryBox.Core.Playback;

/// <summary>
/// Enqueues <see cref="SavePosition"/> periodically. The interval is re-read after every tick.
/// </summary>
internal sealed class PeriodicSaveService(ICommandQueue queue, ISettingsReader settings, TimeProvider timeProvider)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var interval = TimeSpan.FromSeconds(settings.Get(StoryBoxSettings.SavePositionIntervalSeconds));
            await Task.Delay(interval, timeProvider, stoppingToken);
            queue.TryEnqueue(new SavePosition());
        }
    }
}
