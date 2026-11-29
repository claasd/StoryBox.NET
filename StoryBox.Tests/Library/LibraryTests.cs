using Microsoft.Extensions.Options;
using StoryBox.Core.Library;

namespace StoryBox.Tests.Library;

public sealed class LibraryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("storybox-tests-").FullName;
    private readonly FileSystemAudiobookLibrary _library;

    public LibraryTests() =>
        _library = new FileSystemAudiobookLibrary(Options.Create(new LibraryOptions { Path = _root }));

    [Fact]
    public void NaturalSort_OrdersNumbersNumerically()
    {
        string[] names = ["Track 10.mp3", "track 2.mp3", "Track 1.mp3", "Track 01b.mp3", "Intro.mp3"];

        var sorted = names.Order(NaturalStringComparer.Instance).ToArray();

        Assert.Equal(["Intro.mp3", "Track 1.mp3", "Track 01b.mp3", "track 2.mp3", "Track 10.mp3"], sorted);
    }

    [Fact]
    public void GetTracks_ReturnsOnlyAudioFiles_NaturallySorted()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "book"));
        foreach (var name in new[] { "10.mp3", "2.MP3", "1.mp3", "cover.jpg" })
        {
            File.WriteAllText(Path.Combine(folder.FullName, name), string.Empty);
        }

        Assert.Equal(["1.mp3", "2.MP3", "10.mp3"], _library.GetTracks("book"));
    }

    [Fact]
    public void GetTracks_MissingFolder_ReturnsEmpty() =>
        Assert.Empty(_library.GetTracks("missing"));

    [Theory]
    [InlineData("..")]
    [InlineData("../other")]
    [InlineData("a/b")]
    public void FolderOutsideLibrary_Throws(string folderName) =>
        Assert.Throws<ArgumentException>(() => _library.GetTracks(folderName));

    [Fact]
    public void GetTrackPath_RejectsPathInFileName() =>
        Assert.Throws<ArgumentException>(() => _library.GetTrackPath("book", "../x.mp3"));

    [Fact]
    public async Task SaveTrack_WritesFile_WithoutLeftovers()
    {
        await Save("01.mp3", 10);

        Assert.Equal(["01.mp3"], _library.GetTracks("book"));
        Assert.Equal(10, new FileInfo(Path.Combine(_root, "book", "01.mp3")).Length);
        Assert.Single(Directory.GetFiles(Path.Combine(_root, "book")));
    }

    [Fact]
    public async Task SaveTrack_Existing_ThrowsUnlessOverwrite()
    {
        await Save("01.mp3", 10);

        var ex = await Assert.ThrowsAsync<TrackUploadException>(() => Save("01.mp3", 20));
        Assert.Equal(TrackUploadError.AlreadyExists, ex.Error);

        await Save("01.mp3", 20, overwrite: true);
        Assert.Equal(20, new FileInfo(Path.Combine(_root, "book", "01.mp3")).Length);
    }

    [Theory]
    [InlineData("../x.mp3")]
    [InlineData("cover.jpg")]
    [InlineData(".hidden.mp3")]
    public async Task SaveTrack_InvalidName_Throws(string fileName)
    {
        var ex = await Assert.ThrowsAsync<TrackUploadException>(() => Save(fileName, 1));
        Assert.Equal(TrackUploadError.InvalidName, ex.Error);
    }

    [Fact]
    public async Task SaveTrack_TooLarge_ThrowsAndCleansUp()
    {
        var library = new FileSystemAudiobookLibrary(Options.Create(new LibraryOptions { Path = _root, MaxUploadMb = 1 }));

        // Length unknown (null) => limit is enforced while streaming.
        var ex = await Assert.ThrowsAsync<TrackUploadException>(() =>
            library.SaveTrackAsync("book", "big.mp3", new MemoryStream(new byte[(1024 * 1024) + 1]), null, false, CancellationToken.None));

        Assert.Equal(TrackUploadError.TooLarge, ex.Error);
        Assert.Empty(Directory.GetFiles(Path.Combine(_root, "book")));
    }

    private Task Save(string fileName, int size, bool overwrite = false) =>
        _library.SaveTrackAsync("book", fileName, new MemoryStream(new byte[size]), size, overwrite, CancellationToken.None);

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
