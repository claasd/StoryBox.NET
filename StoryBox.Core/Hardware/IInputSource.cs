namespace StoryBox.Core.Hardware;

/// <summary>
/// Source of raw input events from buttons and the rotary encoder.
/// </summary>
public interface IInputSource
{
    event EventHandler<InputEvent>? InputReceived;
}
