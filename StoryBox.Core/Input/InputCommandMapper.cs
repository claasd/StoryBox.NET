using StoryBox.Core.Commands;
using StoryBox.Core.Hardware;
using StoryBox.Core.Model;
using StoryBox.Core.Settings;

namespace StoryBox.Core.Input;

/// <summary>
/// Translates raw input events into commands using the button configuration.
/// </summary>
public sealed class InputCommandMapper(ISettingsReader settings)
{
    /// <returns>The command, or <c>null</c> if the input is not bound.</returns>
    public StoryBoxCommand? Map(InputEvent inputEvent, IReadOnlyDictionary<int, ButtonConfig> buttons) =>
        inputEvent switch
        {
            EncoderRotated r => new VolumeChange(r.Steps * settings.Get(StoryBoxSettings.VolumeStep)),
            ButtonClicked c => MapButton(c.ButtonId, buttons, b => (b.ClickAction, b.ClickParam)),
            ButtonLongPressed l => MapButton(l.ButtonId, buttons, b => (b.LongPressAction, b.LongPressParam)),
            _ => null,
        };

    private StoryBoxCommand? MapButton(
        int buttonId,
        IReadOnlyDictionary<int, ButtonConfig> buttons,
        Func<ButtonConfig, (ButtonAction? Action, int? Param)> select)
    {
        if (!buttons.TryGetValue(buttonId, out var button) || !button.Enabled)
        {
            return null;
        }

        var (action, param) = select(button);
        return action is { } a ? ActionDefinitions.CreateCommand(a, param, settings) : null;
    }
}
