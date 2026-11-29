using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StoryBox.Core.Playback;
using StoryBox.Core.Settings;

namespace StoryBox.Core.Commands;

/// <summary>
/// Single consumer of the <see cref="ICommandQueue"/>. Processes commands strictly in order.
/// </summary>
internal sealed class CommandProcessor(
    ICommandQueue queue,
    PlaybackController controller,
    IAudioPlayer player,
    ISettingsService settings,
    ILogger<CommandProcessor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        player.EndReached += OnEndReached;
        settings.SettingsChanged += OnSettingsChanged;
        try
        {
            controller.Initialize();

            await foreach (var command in queue.ReadAllAsync(stoppingToken))
            {
                logger.LogDebug("Processing {Command}", command);
                try
                {
                    await controller.HandleAsync(command, stoppingToken);
                    command.Completion?.TrySetResult();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // A single failing command must not stop the processor.
                    logger.LogError(ex, "Error while processing {Command}", command);
                    command.Completion?.TrySetException(ex);
                }
            }
        }
        finally
        {
            player.EndReached -= OnEndReached;
            settings.SettingsChanged -= OnSettingsChanged;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        try
        {
            await controller.ShutdownAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while saving position on shutdown");
        }
    }

    // Capture the generation at event time, so the controller can detect stale events.
    private void OnEndReached(object? sender, EventArgs e) =>
        queue.TryEnqueue(new TrackEnded(controller.TrackGeneration));

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e) =>
        queue.TryEnqueue(new ApplySettings());
}
