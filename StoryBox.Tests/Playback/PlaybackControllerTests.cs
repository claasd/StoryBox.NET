using Microsoft.Extensions.Logging.Abstractions;
using StoryBox.Core.Commands;
using StoryBox.Core.Model;
using StoryBox.Core.Playback;
using StoryBox.Core.Settings;
using StoryBox.Tests.TestDoubles;

namespace StoryBox.Tests.Playback;

public class PlaybackControllerTests
{
    private const string BookCard = "CARD-BOOK";
    private const string OtherCard = "CARD-OTHER";
    private const string Folder = "book";
    private const string OtherFolder = "other";

    private static readonly TimeSpan TrackLength = TimeSpan.FromMinutes(10);

    private readonly FakeAudioPlayer _player = new();
    private readonly FakeAudiobookLibrary _library = new();
    private readonly InMemoryCardRepository _cards = new();
    private readonly InMemoryAudiobookRepository _audiobooks = new();
    private readonly InMemoryPlaybackStateRepository _states = new();
    private readonly Dictionary<string, string> _settings = new(StringComparer.Ordinal);
    private readonly PlaybackController _controller;

    public PlaybackControllerTests()
    {
        _library.Folders[Folder] = ["01.mp3", "02.mp3", "03.mp3"];
        _library.Folders[OtherFolder] = ["a.mp3"];
        _audiobooks.Add(1, Folder);
        _audiobooks.Add(2, OtherFolder);
        _cards.Add(BookCard, 1);
        _cards.Add(OtherCard, 2);

        _controller = new PlaybackController(
            _player, _library, _cards, _audiobooks, _states,
            new SettingsSnapshot(_settings), TimeProvider.System, NullLogger<PlaybackController>.Instance);
        _controller.Initialize();
    }

    private Task Send(StoryBoxCommand command) => _controller.HandleAsync(command, CancellationToken.None);

    private void SaveState(string file, TimeSpan position, bool completed = false) =>
        _states.States[1] = new PlaybackState(1, file, position, completed, DateTimeOffset.UtcNow);

    // --- Card placed ---

    [Fact]
    public async Task NewBook_StartsAtFirstTrack()
    {
        await Send(new CardPlaced(BookCard));

        Assert.Equal(PlaybackStatus.Playing, _controller.Current.Status);
        Assert.Equal("book/01.mp3", _player.OpenedFile);
        Assert.Equal(TimeSpan.Zero, _player.Position);
        Assert.True(_player.IsPlaying);
    }

    [Fact]
    public async Task SavedBook_ResumesAtSavedTrackMinusRewind()
    {
        SaveState("02.mp3", TimeSpan.FromSeconds(100));

        await Send(new CardPlaced(BookCard));

        Assert.Equal("book/02.mp3", _player.OpenedFile);
        Assert.Equal(TimeSpan.FromSeconds(95), _player.Position);
    }

    [Fact]
    public async Task SavedFileMissing_StartsFromBeginning()
    {
        SaveState("deleted.mp3", TimeSpan.FromSeconds(100));

        await Send(new CardPlaced(BookCard));

        Assert.Equal("book/01.mp3", _player.OpenedFile);
        Assert.Equal(TimeSpan.Zero, _player.Position);
    }

    [Fact]
    public async Task CompletedBook_StartsFromBeginning()
    {
        SaveState("03.mp3", TimeSpan.FromSeconds(100), completed: true);

        await Send(new CardPlaced(BookCard));

        Assert.Equal("book/01.mp3", _player.OpenedFile);
        Assert.Equal(TimeSpan.Zero, _player.Position);
    }

    [Fact]
    public async Task UnknownCard_IsRegisteredAndReportedAsNotAssigned()
    {
        await Send(new CardPlaced("NEW"));

        Assert.Equal(PlaybackStatus.CardNotAssigned, _controller.Current.Status);
        Assert.Equal("NEW", _controller.Current.CardUid);
        Assert.True(_cards.Cards.ContainsKey("NEW"));
        Assert.Null(_player.OpenedFile);
    }

    [Fact]
    public async Task EmptyFolder_ReportsNoTracks()
    {
        _library.Folders[Folder] = [];

        await Send(new CardPlaced(BookCard));

        Assert.Equal(PlaybackStatus.NoTracks, _controller.Current.Status);
        Assert.Null(_player.OpenedFile);
    }

    // --- Card removed / replaced ---

    [Fact]
    public async Task CardRemoved_PausesAndSavesPosition()
    {
        await Send(new CardPlaced(BookCard));
        _player.Position = TimeSpan.FromSeconds(42);

        await Send(new CardRemoved());

        Assert.Equal(PlaybackStatus.Paused, _controller.Current.Status);
        Assert.False(_player.IsPlaying);
        Assert.Equal(new { File = "01.mp3", Position = TimeSpan.FromSeconds(42), Completed = false },
            new { File = _states.States[1].CurrentFile, _states.States[1].Position, Completed = _states.States[1].IsCompleted });
    }

    [Fact]
    public async Task SameCardReplaced_ResumesWithRewindWithoutReopening()
    {
        await Send(new CardPlaced(BookCard));
        _player.Position = TimeSpan.FromSeconds(42);
        await Send(new CardRemoved());

        await Send(new CardPlaced(BookCard));

        Assert.Equal(PlaybackStatus.Playing, _controller.Current.Status);
        Assert.Equal(TimeSpan.FromSeconds(37), _player.Position);
        Assert.Single(_player.OpenHistory);
    }

    [Fact]
    public async Task OtherCardPlaced_SavesPreviousBookAndStartsNewOne()
    {
        await Send(new CardPlaced(BookCard));
        _player.Position = TimeSpan.FromSeconds(42);

        await Send(new CardPlaced(OtherCard));

        Assert.Equal(TimeSpan.FromSeconds(42), _states.States[1].Position);
        Assert.Equal("other/a.mp3", _player.OpenedFile);
        Assert.Equal(2, _controller.Current.AudiobookId);
    }

    // --- Play / pause ---

    [Fact]
    public async Task PlayPause_TogglesAndSavesOnPause()
    {
        await Send(new CardPlaced(BookCard));

        await Send(new PlayPause());
        Assert.Equal(PlaybackStatus.Paused, _controller.Current.Status);
        Assert.Equal(1, _states.SaveCount);

        await Send(new PlayPause());
        Assert.Equal(PlaybackStatus.Playing, _controller.Current.Status);
        Assert.True(_player.IsPlaying);
    }

    [Fact]
    public async Task Play_WithoutAudiobook_DoesNothing()
    {
        await Send(new Play());

        Assert.Equal(PlaybackStatus.Idle, _controller.Current.Status);
        Assert.False(_player.IsPlaying);
    }

    // --- Seek ---

    [Fact]
    public async Task Seek_WithinTrack()
    {
        await Send(new CardPlaced(BookCard));
        _player.Position = TimeSpan.FromSeconds(100);

        await Send(new Seek(30));

        Assert.Equal("book/01.mp3", _player.OpenedFile);
        Assert.Equal(TimeSpan.FromSeconds(130), _player.Position);
    }

    [Fact]
    public async Task Seek_ForwardAcrossTrackBoundary_ContinuesInNextTrack()
    {
        await Send(new CardPlaced(BookCard));
        _player.Position = TrackLength - TimeSpan.FromSeconds(10);

        await Send(new Seek(30));

        Assert.Equal("book/02.mp3", _player.OpenedFile);
        Assert.Equal(TimeSpan.FromSeconds(20), _player.Position);
        Assert.True(_player.IsPlaying);
    }

    [Fact]
    public async Task Seek_BackwardAcrossTrackBoundary_ContinuesInPreviousTrack()
    {
        SaveState("02.mp3", TimeSpan.FromSeconds(15)); // resumes at 10 s
        await Send(new CardPlaced(BookCard));

        await Send(new Seek(-30));

        Assert.Equal("book/01.mp3", _player.OpenedFile);
        Assert.Equal(TrackLength - TimeSpan.FromSeconds(20), _player.Position);
    }

    [Fact]
    public async Task Seek_BackwardBeforeFirstTrack_ClampsToStart()
    {
        await Send(new CardPlaced(BookCard));
        _player.Position = TimeSpan.FromSeconds(10);

        await Send(new Seek(-30));

        Assert.Equal("book/01.mp3", _player.OpenedFile);
        Assert.Equal(TimeSpan.Zero, _player.Position);
    }

    [Fact]
    public async Task Seek_WhilePaused_StaysPaused()
    {
        await Send(new CardPlaced(BookCard));
        await Send(new Pause());
        _player.Position = TrackLength - TimeSpan.FromSeconds(10);

        await Send(new Seek(30));

        Assert.Equal("book/02.mp3", _player.OpenedFile);
        Assert.False(_player.IsPlaying);
        Assert.Equal(PlaybackStatus.Paused, _controller.Current.Status);
    }

    [Fact]
    public async Task Seek_PastEndOfLastTrack_FinishesBook()
    {
        SaveState("03.mp3", TrackLength - TimeSpan.FromSeconds(5));
        await Send(new CardPlaced(BookCard));

        await Send(new Seek(30));

        Assert.Equal(PlaybackStatus.Finished, _controller.Current.Status);
        Assert.True(_states.States[1].IsCompleted);
    }

    // --- Track end ---

    [Fact]
    public async Task TrackEnded_PlaysNextTrack()
    {
        await Send(new CardPlaced(BookCard));

        await Send(new TrackEnded(_controller.TrackGeneration));

        Assert.Equal("book/02.mp3", _player.OpenedFile);
        Assert.True(_player.IsPlaying);
    }

    [Fact]
    public async Task TrackEnded_StaleGeneration_IsIgnored()
    {
        await Send(new CardPlaced(BookCard));
        var staleGeneration = _controller.TrackGeneration;
        await Send(new NextTrack());

        await Send(new TrackEnded(staleGeneration));

        Assert.Equal("book/02.mp3", _player.OpenedFile);
    }

    [Fact]
    public async Task TrackEnded_OnLastTrack_FinishesAndRestartsOnNextPlacement()
    {
        SaveState("03.mp3", TimeSpan.FromSeconds(100));
        await Send(new CardPlaced(BookCard));

        await Send(new TrackEnded(_controller.TrackGeneration));
        Assert.Equal(PlaybackStatus.Finished, _controller.Current.Status);
        Assert.True(_states.States[1].IsCompleted);

        await Send(new CardRemoved());
        await Send(new CardPlaced(BookCard));
        Assert.Equal("book/01.mp3", _player.OpenedFile);
        Assert.Equal(PlaybackStatus.Playing, _controller.Current.Status);
    }

    // --- Track navigation ---

    [Fact]
    public async Task PrevTrack_OnFirstTrack_RestartsTrack()
    {
        await Send(new CardPlaced(BookCard));
        _player.Position = TimeSpan.FromSeconds(100);

        await Send(new PrevTrack());

        Assert.Equal("book/01.mp3", _player.OpenedFile);
        Assert.Equal(TimeSpan.Zero, _player.Position);
    }

    [Fact]
    public async Task RestartBook_StartsFirstTrackAndSaves()
    {
        SaveState("03.mp3", TimeSpan.FromSeconds(100));
        await Send(new CardPlaced(BookCard));

        await Send(new RestartBook());

        Assert.Equal("book/01.mp3", _player.OpenedFile);
        Assert.Equal("01.mp3", _states.States[1].CurrentFile);
        Assert.Equal(TimeSpan.Zero, _states.States[1].Position);
    }

    // --- Volume ---

    [Fact]
    public void Initialize_SetsDefaultVolume()
    {
        Assert.Equal(StoryBoxSettings.DefaultVolume.Default, _player.Volume);
        Assert.Equal(StoryBoxSettings.DefaultVolume.Default, _controller.Current.Volume);
    }

    [Theory]
    [InlineData(10, 50)]
    [InlineData(100, 80)] // max volume default
    [InlineData(-100, 0)]
    public async Task VolumeChange_IsClampedToRange(int delta, int expected)
    {
        await Send(new VolumeChange(delta));

        Assert.Equal(expected, _player.Volume);
    }

    [Fact]
    public async Task ApplySettings_ClampsVolumeToNewMaximum()
    {
        await Send(new SetVolume(70));
        _settings[StoryBoxSettings.MaxVolume.Key] = "50";

        await Send(new ApplySettings());

        Assert.Equal(50, _player.Volume);
    }

    // --- Saving ---

    [Fact]
    public async Task SavePosition_OnlyWhilePlaying()
    {
        await Send(new CardPlaced(BookCard));
        await Send(new SavePosition());
        Assert.Equal(1, _states.SaveCount);

        await Send(new Pause()); // saves once
        await Send(new SavePosition());
        Assert.Equal(2, _states.SaveCount);
    }

    [Fact]
    public async Task Shutdown_SavesPositionAndStopsPlayer()
    {
        await Send(new CardPlaced(BookCard));
        _player.Position = TimeSpan.FromSeconds(42);

        await _controller.ShutdownAsync(CancellationToken.None);

        Assert.Equal(TimeSpan.FromSeconds(42), _states.States[1].Position);
        Assert.Null(_player.OpenedFile);
    }
}
