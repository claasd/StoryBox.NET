using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StoryBox.Core.Hardware;
using StoryBox.Hardware.Fakes;
using StoryBox.Hardware.Rfid;

namespace StoryBox.Hardware;

public static class HardwareServiceCollectionExtensions
{
    /// <summary>
    /// Registers fake or real hardware. Call after <c>AddStoryBoxCore</c>, so the hardware is
    /// started after the settings have been loaded.
    /// </summary>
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
            services.AddSingleton<IHardwareStatusProvider, FakeHardwareStatusProvider>();
        }
        else
        {
            services.AddSingleton<SwitchableRfidReader>();
            services.AddSingleton<IRfidReader>(sp => sp.GetRequiredService<SwitchableRfidReader>());
            services.AddSingleton<HardwareManager>();
            services.AddSingleton<IInputSource>(sp => sp.GetRequiredService<HardwareManager>());
            services.AddSingleton<IHardwareStatusProvider>(sp => sp.GetRequiredService<HardwareManager>());
            services.AddHostedService(sp => sp.GetRequiredService<HardwareManager>());
        }

        return services;
    }
}
