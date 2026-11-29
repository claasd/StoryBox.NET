using Microsoft.Extensions.Hosting;

namespace StoryBox.Core.Settings;

/// <summary>
/// Loads the settings before other hosted services start.
/// Must be registered as the first hosted service.
/// </summary>
internal sealed class SettingsInitializer(ISettingsService settings) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => settings.InitializeAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
