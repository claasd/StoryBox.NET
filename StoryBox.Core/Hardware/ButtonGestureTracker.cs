namespace StoryBox.Core.Hardware;

/// <summary>
/// Decides between click and long press for one button. The long press fires as soon as the
/// threshold is reached; the release afterwards does not produce a click.
/// </summary>
public sealed class ButtonGestureTracker(int buttonId)
{
    private bool _pressed;
    private bool _longPressFired;

    public void OnDown()
    {
        _pressed = true;
        _longPressFired = false;
    }

    /// <returns>The long-press event, or <c>null</c> if not applicable.</returns>
    public InputEvent? OnHoldThresholdReached()
    {
        if (!_pressed || _longPressFired)
        {
            return null;
        }

        _longPressFired = true;
        return new ButtonLongPressed(buttonId);
    }

    /// <returns>The click event, or <c>null</c> if a long press already fired.</returns>
    public InputEvent? OnUp()
    {
        if (!_pressed)
        {
            return null;
        }

        _pressed = false;
        return _longPressFired ? null : new ButtonClicked(buttonId);
    }
}
