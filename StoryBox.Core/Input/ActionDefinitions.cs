using StoryBox.Core.Commands;
using StoryBox.Core.Settings;

namespace StoryBox.Core.Input;

/// <param name="Key">Resource key suffix of the label (<c>ActionParam.{Key}</c>).</param>
/// <param name="DefaultValue">Default value; <c>null</c> = taken from a setting at runtime.</param>
public sealed record ActionParameter(string Key, string Unit, int? DefaultValue, int Min, int Max)
{
    public string Label => CoreText.Get($"ActionParam.{Key}");
}

/// <summary>Describes a button action for the UI (localized label, optional parameter).</summary>
public sealed record ActionDefinition(ButtonAction Action, ActionParameter? Parameter)
{
    public string Label => CoreText.Get($"Action.{Action}");
}

/// <summary>
/// Registry of all button actions. Adding an action = enum member + entry here + case in
/// <see cref="CreateCommand"/> + label in the core resources (<c>Action.{Name}</c>); the UI renders it automatically.
/// </summary>
public static class ActionDefinitions
{
    private static readonly ActionParameter VolumeStepParameter =
        new("Step", "%", DefaultValue: null, Min: 1, Max: 50);

    public static IReadOnlyList<ActionDefinition> All { get; } =
    [
        new(ButtonAction.PlayPause, null),
        new(ButtonAction.Play, null),
        new(ButtonAction.Pause, null),
        new(ButtonAction.Seek, new ActionParameter("Seconds", "s", 30, -3600, 3600)),
        new(ButtonAction.NextTrack, null),
        new(ButtonAction.PrevTrack, null),
        new(ButtonAction.RestartTrack, null),
        new(ButtonAction.RestartBook, null),
        new(ButtonAction.VolumeUp, VolumeStepParameter),
        new(ButtonAction.VolumeDown, VolumeStepParameter),
    ];

    private static readonly Dictionary<ButtonAction, ActionDefinition> ByAction = All.ToDictionary(a => a.Action);

    public static ActionDefinition Get(ButtonAction action) => ByAction[action];

    /// <summary>
    /// Creates the command for an action. The parameter is clamped to its range; if missing, the default is used.
    /// </summary>
    public static StoryBoxCommand CreateCommand(ButtonAction action, int? parameter, ISettingsReader settings)
    {
        var value = ResolveParameter(Get(action).Parameter, parameter, settings);

        return action switch
        {
            ButtonAction.Play => new Play(),
            ButtonAction.Pause => new Pause(),
            ButtonAction.PlayPause => new PlayPause(),
            ButtonAction.Seek => new Seek(value),
            ButtonAction.NextTrack => new NextTrack(),
            ButtonAction.PrevTrack => new PrevTrack(),
            ButtonAction.RestartTrack => new RestartTrack(),
            ButtonAction.RestartBook => new RestartBook(),
            ButtonAction.VolumeUp => new VolumeChange(value),
            ButtonAction.VolumeDown => new VolumeChange(-value),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };
    }

    private static int ResolveParameter(ActionParameter? definition, int? parameter, ISettingsReader settings)
    {
        if (definition is null)
        {
            return 0;
        }

        var value = parameter ?? definition.DefaultValue ?? settings.Get(StoryBoxSettings.VolumeStep);
        return Math.Clamp(value, definition.Min, definition.Max);
    }
}
