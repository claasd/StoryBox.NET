using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StoryBox.Core;
using StoryBox.Core.Model;
using StoryBox.Core.Persistence;
using StoryBox.Core.Playback;
using StoryBox.Hardware;
using StoryBox.Hardware.Fakes;
using StoryBox.Tests.TestDoubles;

namespace StoryBox.Tests.Integration;

/// <summary>
/// End-to-end through DI: fake RFID reader → monitor → queue → processor → controller → player.
/// </summary>
public sealed class CoreHostTests : IAsyncLifetime
{
    private readonly FakeAudioPlayer _player = new();
    private readonly InMemoryPlaybackStateRepository _states = new();
    private IHost _host = null!;

    public async Task InitializeAsync()
    {
        var cards = new InMemoryCardRepository();
        cards.Add("CARD", 1);
        var audiobooks = new InMemoryAudiobookRepository();
        audiobooks.Add(1, "book");
        var library = new FakeAudiobookLibrary();
        library.Folders["book"] = ["01.mp3", "02.mp3"];

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Hardware:UseFakes"] = "true" })
            .Build();

        var builder = Host.CreateApplicationBuilder();
        builder.Services
            .AddStoryBoxCore(configuration)
            .AddStoryBoxHardware(configuration)
            .AddSingleton<IAudioPlayer>(_player)
            .AddSingleton<ICardRepository>(cards)
            .AddSingleton<IAudiobookRepository>(audiobooks)
            .AddSingleton<IPlaybackStateRepository>(_states)
            .AddSingleton<ISettingsStore>(new InMemorySettingsStore())
            .AddSingleton<IButtonRepository>(new StaticButtonRepository())
            .AddSingleton<StoryBox.Core.Library.IAudiobookLibrary>(library);

        _host = builder.Build();
        await _host.StartAsync();
    }

    [Fact]
    public async Task PlacingAndRemovingCard_PlaysPausesAndSaves()
    {
        var reader = _host.Services.GetRequiredService<FakeRfidReader>();
        var state = _host.Services.GetRequiredService<IPlayerStateProvider>();

        reader.PlaceCard("CARD");
        await WaitUntil(() => state.Current.Status == PlaybackStatus.Playing);
        Assert.Equal("book/01.mp3", _player.OpenedFile);

        _player.RaiseEndReached();
        await WaitUntil(() => state.Current.TrackIndex == 1);
        Assert.Equal("book/02.mp3", _player.OpenedFile);

        reader.RemoveCard();
        await WaitUntil(() => state.Current.Status == PlaybackStatus.Paused);
        Assert.Equal("02.mp3", _states.States[1].CurrentFile);
    }

    [Fact]
    public async Task ButtonClick_IsMappedAndProcessed()
    {
        var reader = _host.Services.GetRequiredService<FakeRfidReader>();
        var input = _host.Services.GetRequiredService<FakeInputSource>();
        var state = _host.Services.GetRequiredService<IPlayerStateProvider>();

        reader.PlaceCard("CARD");
        await WaitUntil(() => state.Current.Status == PlaybackStatus.Playing);

        input.Click(StaticButtonRepository.PlayPauseButtonId);
        await WaitUntil(() => state.Current.Status == PlaybackStatus.Paused);

        input.Rotate(2);
        await WaitUntil(() => state.Current.Volume == 50);
    }

    public async Task DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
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

    private sealed class StaticButtonRepository : IButtonRepository
    {
        public const int PlayPauseButtonId = 1;

        public Task<IReadOnlyList<ButtonConfig>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ButtonConfig>>(
            [
                new ButtonConfig(PlayPauseButtonId, "Play", 5, true,
                    StoryBox.Core.Input.ButtonAction.PlayPause, null, null, null, null),
            ]);
    }
}
