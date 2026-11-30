using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StoryBox.Core.Commands;

namespace StoryBox.Core.Hardware;

/// <summary>
/// Polls the <see cref="IRfidReader"/> and enqueues card placed/removed commands.
/// </summary>
internal sealed class RfidMonitorService(
    IRfidReader reader,
    ICommandQueue queue,
    StartupGate startupGate,
    TimeProvider timeProvider,
    ILogger<RfidMonitorService> logger) : BackgroundService
{
    internal static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);
    internal const int RemovalThreshold = 3;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Cards are read once the box is ready (after the startup jingle).
        await startupGate.WaitAsync(stoppingToken);

        var tracker = new RfidPresenceTracker(RemovalThreshold);
        var readFailing = false;
        using var timer = new PeriodicTimer(PollInterval, timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            string? uid;
            try
            {
                uid = reader.ReadCardUid();
                if (readFailing)
                {
                    logger.LogInformation("RFID reader recovered");
                    readFailing = false;
                }
            }
            catch (Exception ex)
            {
                // Log only the first failure of a series to avoid flooding the log every 250 ms.
                if (!readFailing)
                {
                    logger.LogWarning(ex, "RFID read failed");
                    readFailing = true;
                }

                uid = null;
            }

            if (tracker.Update(uid) is { } command)
            {
                logger.LogDebug("RFID: {Command}", command);
                queue.TryEnqueue(command);
            }
        }
    }
}
