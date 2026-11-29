using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
    /// <see cref="IRfidReader"/> and <see cref="IInputSource"/>.
    /// </summary>
    public static IServiceCollection AddStoryBoxCore(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.Configure<LibraryOptions>(configuration.GetSection(LibraryOptions.SectionName));
        services.AddSingleton<IAudiobookLibrary, FileSystemAudiobookLibrary>();

        services.AddSingleton<ICommandQueue, CommandQueue>();

        services.AddSingleton<SettingsService>();
        services.AddSingleton<ISettingsService>(sp => sp.GetRequiredService<SettingsService>());
        services.AddSingleton<ISettingsReader>(sp => sp.GetRequiredService<SettingsService>());

        services.AddSingleton<PlaybackController>();
        services.AddSingleton<IPlayerStateProvider>(sp => sp.GetRequiredService<PlaybackController>());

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
