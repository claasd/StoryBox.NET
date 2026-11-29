using StoryBox.Core.Input;

namespace StoryBox.Core.Model;

/// <summary>
/// Configuration of a physical button.
/// </summary>
/// <param name="Pin">BCM GPIO number.</param>
/// <param name="LongPressMs">Hold threshold. The long-press action fires as soon as it is reached.</param>
public sealed record ButtonConfig(
    int Id,
    string Name,
    int Pin,
    bool Enabled,
    ButtonAction? ClickAction,
    int? ClickParam,
    ButtonAction? LongPressAction,
    int? LongPressMs,
    int? LongPressParam);
