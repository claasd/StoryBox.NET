using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using StoryBox.Core.Persistence;
using StoryBox.Data.Repositories;

namespace StoryBox.Data;

public static class DataServiceCollectionExtensions
{
    public static IServiceCollection AddStoryBoxData(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .PostConfigure<IHostEnvironment>((options, environment) =>
                options.Path = Path.GetFullPath(options.Path, environment.ContentRootPath));

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<SqliteConnectionFactory>();
        services.AddSingleton<DatabaseMigrator>();

        services.AddSingleton<ICardRepository, CardRepository>();
        services.AddSingleton<IAudiobookRepository, AudiobookRepository>();
        services.AddSingleton<IPlaybackStateRepository, PlaybackStateRepository>();
        services.AddSingleton<IButtonRepository, ButtonRepository>();
        services.AddSingleton<ISettingsStore, SettingsStore>();

        return services;
    }

    /// <summary>
    /// Creates or migrates the database. Call before the host is started.
    /// </summary>
    public static Task MigrateStoryBoxDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<DatabaseMigrator>().MigrateAsync(cancellationToken);
}
