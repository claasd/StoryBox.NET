using StoryBox.Core.Commands;
using StoryBox.Core.Library;
using StoryBox.Tests.TestDoubles;

namespace StoryBox.Tests.Library;

public class AudiobookServiceTests
{
    private readonly InMemoryAudiobookRepository _audiobooks = new();
    private readonly InMemoryPlaybackStateRepository _states = new();
    private readonly FakeAudiobookLibrary _library = new();
    private readonly ImmediateCommandQueue _queue = new();
    private readonly AudiobookService _service;

    public AudiobookServiceTests() => _service = new AudiobookService(_audiobooks, _states, _library, _queue);

    [Fact]
    public async Task Create_CreatesFolderAndEntry()
    {
        var book = await _service.CreateAsync(" Der Räuber ", "Der Räuber", CancellationToken.None);

        Assert.Equal("Der Räuber", book.Name);
        Assert.Contains("Der Räuber", _library.Folders.Keys);
    }

    [Theory]
    [InlineData("a/b")]
    [InlineData("..")]
    [InlineData("")]
    public async Task Create_InvalidFolder_Throws(string folder) =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync("Name", folder, CancellationToken.None));

    [Fact]
    public async Task Delete_UnloadsDeletesFolderAndEntry()
    {
        var book = await _service.CreateAsync("Buch", "buch", CancellationToken.None);

        await _service.DeleteAsync(book.Id, CancellationToken.None);

        Assert.Equal([new UnloadAudiobook(book.Id)], _queue.Commands.Select(c => c with { Completion = null }));
        Assert.Empty(_library.Folders);
        Assert.Empty(_audiobooks.Audiobooks);
    }

    [Fact]
    public async Task UnassignedFolders_ExcludesKnownFoldersIgnoringCase()
    {
        await _service.CreateAsync("Buch", "buch", CancellationToken.None);
        _library.Folders["BUCH"] = [];
        _library.Folders["neu"] = [];

        Assert.Equal(["neu"], await _service.GetUnassignedFoldersAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData("Die drei ???: Folge 1", "Die drei ____ Folge 1")]
    [InlineData("  .Hallo. ", "Hallo")]
    public void FolderNames_Suggest_ProducesValidName(string name, string expected)
    {
        Assert.Equal(expected, FolderNames.Suggest(name));
        Assert.Null(FolderNames.Validate(expected));
    }

    private sealed class ImmediateCommandQueue : ICommandQueue
    {
        public List<StoryBoxCommand> Commands { get; } = [];

        public bool TryEnqueue(StoryBoxCommand command)
        {
            Commands.Add(command);
            command.Completion?.TrySetResult();
            return true;
        }

        public IAsyncEnumerable<StoryBoxCommand> ReadAllAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
