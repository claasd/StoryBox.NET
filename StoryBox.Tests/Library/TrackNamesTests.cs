using StoryBox.Core.Library;

namespace StoryBox.Tests.Library;

public class TrackNamesTests
{
    [Fact]
    public void CommonPrefixAndExtension_AreRemoved() =>
        Assert.Equal(
            ["001 - Kapitel 1", "002 - Kapitel 2", "123 - Kapitel 123"],
            TrackNames.ToDisplayNames(
            [
                "Meer [B01C34LYH8] - 001 - Kapitel 1.mp3",
                "Meer [B01C34LYH8] - 002 - Kapitel 2.mp3",
                "Meer [B01C34LYH8] - 123 - Kapitel 123.mp3",
            ]));

    [Fact]
    public void PrefixIsOnlyCutAtSeparator() =>
        Assert.Equal(["Kapitel 1", "Kapitel 10"], TrackNames.ToDisplayNames(["Kapitel 1.mp3", "Kapitel 10.mp3"]));

    [Fact]
    public void SingleTrack_KeepsNameWithoutExtension() =>
        Assert.Equal(["Buch - Teil 1"], TrackNames.ToDisplayNames(["Buch - Teil 1.mp3"]));
}
