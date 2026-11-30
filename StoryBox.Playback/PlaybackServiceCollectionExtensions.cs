using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StoryBox.Core.Playback;
using StoryBox.Playback.Alsa;
using StoryBox.Playback.Jingle;
using StoryBox.Playback.Simulation;
using StoryBox.Playback.Vlc;

namespace StoryBox.Playback;

public static class PlaybackServiceCollectionExtensions
{
    public static IServiceCollection AddStoryBoxPlayback(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(PlaybackOptions.SectionName);
        services.Configure<PlaybackOptions>(section);
        services.TryAddSingleton(TimeProvider.System);

        var options = section.Get<PlaybackOptions>() ?? new PlaybackOptions();
        if (options.Simulate)
        {
            services.AddSingleton<SimulatedAudioPlayer>();
            services.AddSingleton<IAudioPlayer>(sp => sp.GetRequiredService<SimulatedAudioPlayer>());
            services.AddSingleton<IAudioDeviceProvider>(sp => sp.GetRequiredService<SimulatedAudioPlayer>());
        }
        else
        {
            // The engine is owned (and disposed) by the player, so it is not registered separately.
            services.AddSingleton(sp => new VlcAudioPlayer(
                new LibVlcEngine(
                    sp.GetRequiredService<IOptions<PlaybackOptions>>(),
                    sp.GetRequiredService<ILogger<LibVlcEngine>>()),
                sp.GetRequiredService<ILogger<VlcAudioPlayer>>()));
            services.AddSingleton<IAudioPlayer>(sp => sp.GetRequiredService<VlcAudioPlayer>());
            services.AddSingleton<IAudioDeviceProvider>(sp => sp.GetRequiredService<VlcAudioPlayer>());
        }

        services.AddSingleton<AlsaMixer>();
        services.AddHostedService<AlsaVolumeService>();
        services.AddHostedService<StartupJingleService>();

        return services;
    }
}
