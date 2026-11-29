using System.Globalization;
using Microsoft.AspNetCore.Localization;
using StoryBox.Core.Settings;

namespace StoryBox.NET.Localization;

/// <summary>
/// The language is a global setting (<see cref="StoryBoxSettings.Language"/>) for all devices.
/// It is applied to every request (and thereby to the Blazor circuit) and as process default,
/// so messages created by background services use it as well.
/// </summary>
public static class UiCulture
{
    public static string[] Supported => [.. StoryBoxSettings.Language.Options];

    public static void ApplyAsDefault(string language)
    {
        var culture = CultureInfo.GetCultureInfo(language);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    public static IApplicationBuilder UseStoryBoxLocalization(this IApplicationBuilder app) =>
        app.UseRequestLocalization(options =>
        {
            options.SetDefaultCulture(StoryBoxSettings.Language.Default)
                .AddSupportedCultures(Supported)
                .AddSupportedUICultures(Supported);

            options.RequestCultureProviders.Clear();
            options.RequestCultureProviders.Add(new CustomRequestCultureProvider(context =>
            {
                var language = context.RequestServices.GetRequiredService<ISettingsReader>().Get(StoryBoxSettings.Language);
                return Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(language));
            }));
        });
}

/// <summary>Applies the language setting as process default at startup and whenever it changes.</summary>
internal sealed class UiCultureService(ISettingsService settings) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        UiCulture.ApplyAsDefault(settings.Get(StoryBoxSettings.Language));
        settings.SettingsChanged += OnSettingsChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        settings.SettingsChanged -= OnSettingsChanged;
        return Task.CompletedTask;
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (e.Keys.Contains(StoryBoxSettings.Language.Key))
        {
            UiCulture.ApplyAsDefault(settings.Get(StoryBoxSettings.Language));
        }
    }
}
