using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using StoryBox.Core.Commands;
using StoryBox.Core.Hardware;
using StoryBox.Core.Input;
using StoryBox.Core.Library;
using StoryBox.Core.Playback;
using StoryBox.Core.Settings;

namespace StoryBox.Core;

public static class CoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers the core services. Requires implementations of the repositories, <see cref="IAudioPlayer"/>,
    /// <see cref="IRfidReader"/>, <see cref="IInputSource"/> and <see cref="IHardwareStatusProvider"/>.
    /// </summary>
    public static IServiceCollection AddStoryBoxCore(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<LibraryOptions>()
            .Bind(configuration.GetSection(LibraryOptions.SectionName))
            .PostConfigure<IHostEnvironment>((options, environment) =>
                options.Path = Path.GetFullPath(options.Path, environment.ContentRootPath));
        services.AddSingleton<IAudiobookLibrary, FileSystemAudiobookLibrary>();
        services.AddSingleton<AudiobookService>();
        services.AddSingleton<TrackDurationService>();
        services.AddSingleton<LibraryStorageService>();
        services.AddSingleton<CardService>();

        services.AddSingleton<ICommandQueue, CommandQueue>();
        services.AddSingleton<StartupGate>();

        services.AddSingleton<SettingsService>();
        services.AddSingleton<ISettingsService>(sp => sp.GetRequiredService<SettingsService>());
        services.AddSingleton<ISettingsReader>(sp => sp.GetRequiredService<SettingsService>());

        services.AddSingleton<PlaybackController>();
        services.AddSingleton<IPlayerStateProvider>(sp => sp.GetRequiredService<PlaybackController>());

        services.AddSingleton<IHardwareConfigurationService, HardwareConfigurationService>();
        services.AddSingleton<InputCommandMapper>();
        services.AddSingleton<InputBridge>();

        // Hosted services start in registration order: settings must be loaded first.
        services.AddHostedService<SettingsInitializer>();
        services.AddHostedService<CommandProcessor>();
        services.AddHostedService(sp => sp.GetRequiredService<InputBridge>());
        services.AddHostedService<RfidMonitorService>();
        services.AddHostedService<PeriodicSaveService>();

        return services;
    }
}
