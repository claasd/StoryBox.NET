namespace StoryBox.Core.Playback;

public sealed record AudioDevice(string Id, string Description);

/// <summary>Lists the audio output devices available to the player.</summary>
public interface IAudioDeviceProvider
{
    IReadOnlyList<AudioDevice> GetDevices();
}
