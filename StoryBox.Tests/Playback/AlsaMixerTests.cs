using StoryBox.Playback.Alsa;

namespace StoryBox.Tests.Playback;

public class AlsaMixerTests
{
    [Theory]
    [InlineData("plughw:CARD=UACDemoV10,DEV=0", "UACDemoV10")]
    [InlineData("default:CARD=UACDemoV10", "UACDemoV10")]
    [InlineData("hw:1,0", "1")]
    [InlineData("plughw:2,0", "2")]
    [InlineData("default", null)]
    public void GetCard(string deviceId, string? expected) =>
        Assert.Equal(expected, AlsaMixer.GetCard(deviceId));

    [Fact]
    public void ParsePlaybackControls_SkipsCaptureOnlyControls()
    {
        const string scontents = """
            Simple mixer control 'PCM',0
              Capabilities: pvolume pvolume-joined pswitch pswitch-joined
              Playback channels: Mono
            Simple mixer control 'Mic',0
              Capabilities: cvolume cvolume-joined cswitch cswitch-joined
              Capture channels: Mono
            Simple mixer control 'Speaker',1
              Capabilities: pvolume pswitch
            """;

        Assert.Equal(["PCM,0", "Speaker,1"], AlsaMixer.ParsePlaybackControls(scontents));
    }
}
