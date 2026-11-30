using Microsoft.Extensions.Hosting.Systemd;

namespace StoryBox.NET.Hosting;

/// <summary>
/// Restarts StoryBox from the web UI: the app stops gracefully (position is saved, hardware released) with exit
/// code <see cref="RestartExitCode"/>, and systemd starts it again (<c>RestartForceExitStatus=3</c> in
/// <c>deploy/storybox.service</c>). Only available when running as systemd service.
/// </summary>
public sealed class AppRestartService(IHostApplicationLifetime lifetime, ILogger<AppRestartService> logger)
{
    public const int RestartExitCode = 3;

    public bool IsAvailable { get; } = SystemdHelpers.IsSystemdService();

    public void Restart()
    {
        if (!IsAvailable)
        {
            throw new InvalidOperationException("Restart is only available when running as systemd service.");
        }

        logger.LogInformation("Restart requested via web UI");
        Environment.ExitCode = RestartExitCode;
        lifetime.StopApplication();
    }
}
