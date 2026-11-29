using StoryBox.Core.Commands;
using StoryBox.Core.Settings;

namespace StoryBox.Core.Input;

/// <param name="DefaultValue">Default value; <c>null</c> = taken from a setting at runtime.</param>
public sealed record ActionParameter(string Label, string Unit, int? DefaultValue, int Min, int Max);

/// <summary>Describes a button action for the UI (label, optional parameter).</summary>
public sealed record ActionDefinition(ButtonAction Action, string Label, ActionParameter? Parameter);

/// <summary>
/// Registry of all button actions. Adding an action = enum member + entry here + case in
/// <see cref="CreateCommand"/>; the UI renders it automatically.
/// </summary>
public static class ActionDefinitions
{
    private static readonly ActionParameter VolumeStepParameter =
        new("Schritt", "%", DefaultValue: null, Min: 1, Max: 50);

    public static IReadOnlyList<ActionDefinition> All { get; } =
    [
        new(ButtonAction.PlayPause, "Play/Pause", null),
        new(ButtonAction.Play, "Play", null),
        new(ButtonAction.Pause, "Pause", null),
        new(ButtonAction.Seek, "Springen", new ActionParameter("Sekunden (+ vor / − zurück)", "s", 30, -3600, 3600)),
        new(ButtonAction.NextTrack, "Nächster Titel", null),
        new(ButtonAction.PrevTrack, "Vorheriger Titel", null),
        new(ButtonAction.RestartTrack, "Titel neu starten", null),
        new(ButtonAction.RestartBook, "Hörbuch neu starten", null),
        new(ButtonAction.VolumeUp, "Lauter", VolumeStepParameter),
        new(ButtonAction.VolumeDown, "Leiser", VolumeStepParameter),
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
