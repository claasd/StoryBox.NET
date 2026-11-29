using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StoryBox.Core.Playback;
using StoryBox.Playback.Simulation;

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
            services.AddSingleton<IAudioPlayer, SimulatedAudioPlayer>();
        }
        else
        {
            // TODO Phase 4: register LibVLCSharp player.
            throw new InvalidOperationException(
                "The VLC player is not implemented yet. Set 'Playback:Simulate' to true.");
        }

        return services;
    }
}
