using StoryBox.Core.Commands;
using StoryBox.Core.Hardware;
using StoryBox.Core.Input;
using StoryBox.Core.Model;
using StoryBox.Core.Settings;

namespace StoryBox.Tests.Input;

public class InputCommandMapperTests
{
    private readonly Dictionary<string, string> _settings = new(StringComparer.Ordinal);
    private readonly InputCommandMapper _mapper;
    private readonly Dictionary<int, ButtonConfig> _buttons;

    public InputCommandMapperTests()
    {
        _mapper = new InputCommandMapper(new SettingsSnapshot(_settings));
        _buttons = new Dictionary<int, ButtonConfig>
        {
            [1] = new(1, "Zurück", 5, true, ButtonAction.Seek, -30, ButtonAction.RestartBook, 5000, null),
            [2] = new(2, "Vor", 6, true, ButtonAction.Seek, null, null, null, null),
            [3] = new(3, "Aus", 13, false, ButtonAction.PlayPause, null, null, null, null),
            [4] = new(4, "Laut", 19, true, ButtonAction.VolumeUp, null, ButtonAction.VolumeDown, 1000, 10),
        };
    }

    [Fact]
    public void Click_MapsClickActionWithParameter() =>
        Assert.Equal(new Seek(-30), _mapper.Map(new ButtonClicked(1), _buttons));

    [Fact]
    public void LongPress_MapsLongPressAction() =>
        Assert.Equal(new RestartBook(), _mapper.Map(new ButtonLongPressed(1), _buttons));

    [Fact]
    public void MissingParameter_UsesActionDefault() =>
        Assert.Equal(new Seek(30), _mapper.Map(new ButtonClicked(2), _buttons));

    [Fact]
    public void LongPressWithoutAction_ReturnsNull() =>
        Assert.Null(_mapper.Map(new ButtonLongPressed(2), _buttons));

    [Fact]
    public void DisabledButton_ReturnsNull() =>
        Assert.Null(_mapper.Map(new ButtonClicked(3), _buttons));

    [Fact]
    public void UnknownButton_ReturnsNull() =>
        Assert.Null(_mapper.Map(new ButtonClicked(99), _buttons));

    [Fact]
    public void VolumeAction_WithoutParameter_UsesVolumeStepSetting()
    {
        _settings[StoryBoxSettings.VolumeStep.Key] = "7";

        Assert.Equal(new VolumeChange(7), _mapper.Map(new ButtonClicked(4), _buttons));
        Assert.Equal(new VolumeChange(-10), _mapper.Map(new ButtonLongPressed(4), _buttons));
    }

    [Fact]
    public void Encoder_MapsToVolumeChangeTimesStep() =>
        Assert.Equal(new VolumeChange(-10), _mapper.Map(new EncoderRotated(-2), _buttons));

    [Fact]
    public void ParameterOutOfRange_IsClamped() =>
        Assert.Equal(new Seek(3600), ActionDefinitions.CreateCommand(ButtonAction.Seek, 99999, new SettingsSnapshot(_settings)));

    [Fact]
    public void EveryActionHasDefinitionAndCommand()
    {
        foreach (var action in Enum.GetValues<ButtonAction>())
        {
            Assert.Equal(action, ActionDefinitions.Get(action).Action);
            Assert.NotNull(ActionDefinitions.CreateCommand(action, null, new SettingsSnapshot(_settings)));
        }
    }
}
