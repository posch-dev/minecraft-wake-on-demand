namespace McWod.App.Check;

/// <summary>
/// Represents one line of the check report with its level and text.
/// </summary>
/// <param name="Level">The kind of the line.</param>
/// <param name="Text">The message text.</param>
public sealed record CheckLine(CheckLevel Level, string Text);
