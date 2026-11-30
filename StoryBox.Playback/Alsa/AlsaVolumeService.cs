using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StoryBox.Core.Settings;

namespace StoryBox.Playback.Alsa;

/// <summary>
/// Sets the hardware volume of the selected ALSA output device to 100 % at startup and whenever the output device
/// or the setting changes (<see cref="StoryBoxSettings.HardwareVolumeFull"/>). Linux only.
/// </summary>
internal sealed class AlsaVolumeService(ISettingsService settings, AlsaMixer mixer, ILogger<AlsaVolumeService> logger)
    : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsLinux())
        {
            return Task.CompletedTask;
        }

        settings.SettingsChanged += OnSettingsChanged;
        Apply();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        settings.SettingsChanged -= OnSettingsChanged;
        return Task.CompletedTask;
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (e.Keys.Contains(StoryBoxSettings.AudioOutputDevice.Key) || e.Keys.Contains(StoryBoxSettings.HardwareVolumeFull.Key))
        {
            Apply();
        }
    }

    /// <summary>Runs in the background; amixer must not block startup or the settings page.</summary>
    private void Apply()
    {
        var device = settings.Get(StoryBoxSettings.AudioOutputDevice);
        if (!settings.Get(StoryBoxSettings.HardwareVolumeFull) || device.Length == 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await mixer.SetFullVolumeAsync(device, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Setting the hardware volume of {Device} failed", device);
            }
        });
    }
}
