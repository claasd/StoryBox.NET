using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StoryBox.Core;
using StoryBox.Core.Persistence;
using StoryBox.Core.Playback;
using StoryBox.Data;
using StoryBox.Hardware;
using StoryBox.Hardware.Fakes;
using StoryBox.Playback;

namespace StoryBox.Tests.Integration;

/// <summary>
/// Same composition as the web host (SQLite, simulated player, fake hardware), without the web UI.
/// </summary>
public sealed class FullStackTests : IAsyncLifetime
{
    private readonly string _root = Directory.CreateTempSubdirectory("storybox-stack-").FullName;
    private IHost _host = null!;

    public async Task InitializeAsync()
    {
        var bookFolder = Directory.CreateDirectory(Path.Combine(_root, "audiobooks", "buch"));
        File.WriteAllText(Path.Combine(bookFolder.FullName, "01.mp3"), string.Empty);
        File.WriteAllText(Path.Combine(bookFolder.FullName, "02.mp3"), string.Empty);

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath = _root });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Path"] = "data/storybox.db",
            ["Library:Path"] = "audiobooks",
            ["Playback:Simulate"] = "true",
            ["Hardware:UseFakes"] = "true",
        });
        builder.Services
            .AddStoryBoxCore(builder.Configuration)
            .AddStoryBoxData(builder.Configuration)
            .AddStoryBoxPlayback(builder.Configuration)
            .AddStoryBoxHardware(builder.Configuration);

        _host = builder.Build();
        await _host.Services.MigrateStoryBoxDatabaseAsync();
        await _host.StartAsync();
    }

    [Fact]
    public async Task NewCard_IsRegistered_AndPlaysAfterAssignment()
    {
        var reader = _host.Services.GetRequiredService<FakeRfidReader>();
        var state = _host.Services.GetRequiredService<IPlayerStateProvider>();
        var cards = _host.Services.GetRequiredService<ICardRepository>();
        var audiobooks = _host.Services.GetRequiredService<IAudiobookRepository>();

        Assert.True(File.Exists(Path.Combine(_root, "data", "storybox.db")));

        reader.PlaceCard("04A1B2C3");
        await WaitUntil(() => state.Current.Status == PlaybackStatus.CardNotAssigned);

        var card = (await cards.GetAllAsync(CancellationToken.None)).Single();
        var book = await audiobooks.CreateAsync("Buch", "buch", CancellationToken.None);
        await cards.AssignAsync(card.Id, book.Id, CancellationToken.None);

        reader.RemoveCard();
        await WaitUntil(() => !state.Current.CardPresent);
        reader.PlaceCard("04A1B2C3");
        await WaitUntil(() => state.Current.Status == PlaybackStatus.Playing);

        Assert.Equal("01.mp3", state.Current.TrackName);
        Assert.Equal(2, state.Current.TrackCount);
    }

    public async Task DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var timeout = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < timeout, "Condition not reached within 5 s.");
            await Task.Delay(20);
        }
    }
}
