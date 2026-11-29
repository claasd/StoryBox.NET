using StoryBox.Core.Input;
using StoryBox.Core.Model;

namespace StoryBox.NET.Components.Shared;

/// <summary>Mutable form model for a <see cref="ButtonConfig"/>.</summary>
public sealed class ButtonEditModel
{
    public const int DefaultLongPressMs = 3000;

    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Pin { get; set; }

    public bool Enabled { get; set; } = true;

    public ButtonAction? ClickAction { get; set; }

    public int? ClickParam { get; set; }

    public ButtonAction? LongPressAction { get; set; }

    public int? LongPressMs { get; set; }

    public int? LongPressParam { get; set; }

    public static ButtonEditModel From(ButtonConfig config) => new()
    {
        Id = config.Id,
        Name = config.Name,
        Pin = config.Pin,
        Enabled = config.Enabled,
        ClickAction = config.ClickAction,
        ClickParam = config.ClickParam,
        LongPressAction = config.LongPressAction,
        LongPressMs = config.LongPressMs,
        LongPressParam = config.LongPressParam,
    };

    public ButtonConfig ToConfig() => new(
        Id,
        Name,
        Pin,
        Enabled,
        ClickAction,
        ClickAction is { } click && ActionDefinitions.Get(click).Parameter is not null ? ClickParam : null,
        LongPressAction,
        LongPressAction is null ? null : LongPressMs,
        LongPressAction is { } hold && ActionDefinitions.Get(hold).Parameter is not null ? LongPressParam : null);
}
