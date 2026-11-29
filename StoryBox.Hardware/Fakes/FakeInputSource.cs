using StoryBox.Core.Hardware;

namespace StoryBox.Hardware.Fakes;

/// <summary>
/// Simulated buttons and rotary encoder, triggered via the web UI.
/// </summary>
public sealed class FakeInputSource : IInputSource
{
    public event EventHandler<InputEvent>? InputReceived;

    public void Click(int buttonId) => Raise(new ButtonClicked(buttonId));

    public void LongPress(int buttonId) => Raise(new ButtonLongPressed(buttonId));

    public void Rotate(int steps)
    {
        if (steps != 0)
        {
            Raise(new EncoderRotated(steps));
        }
    }

    private void Raise(InputEvent inputEvent) => InputReceived?.Invoke(this, inputEvent);
}
