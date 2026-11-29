using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StoryBox.Core.Hardware;
using StoryBox.Hardware.Fakes;

namespace StoryBox.Hardware;

public static class HardwareServiceCollectionExtensions
{
    public static IServiceCollection AddStoryBoxHardware(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(HardwareOptions.SectionName);
        services.Configure<HardwareOptions>(section);

        var options = section.Get<HardwareOptions>() ?? new HardwareOptions();
        if (options.UseFakes)
        {
            services.AddSingleton<FakeRfidReader>();
            services.AddSingleton<IRfidReader>(sp => sp.GetRequiredService<FakeRfidReader>());
            services.AddSingleton<FakeInputSource>();
            services.AddSingleton<IInputSource>(sp => sp.GetRequiredService<FakeInputSource>());
        }
        else
        {
            // TODO Phase 5: register MFRC522 reader and GPIO input source.
            throw new InvalidOperationException(
                "Real hardware is not implemented yet. Set 'Hardware:UseFakes' to true.");
        }

        return services;
    }
}
