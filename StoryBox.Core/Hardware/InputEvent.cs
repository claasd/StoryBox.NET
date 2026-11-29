namespace StoryBox.Core.Hardware;

/// <summary>
/// Raw event from a physical input (button or rotary encoder).
/// </summary>
public abstract record InputEvent;

/// <summary>A button was pressed and released before the long-press threshold.</summary>
public sealed record ButtonClicked(int ButtonId) : InputEvent;

/// <summary>A button was held until its long-press threshold was reached.</summary>
public sealed record ButtonLongPressed(int ButtonId) : InputEvent;

/// <summary>The rotary encoder was turned. Positive = clockwise.</summary>
public sealed record EncoderRotated(int Steps) : InputEvent;
