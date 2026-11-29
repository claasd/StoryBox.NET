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

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
