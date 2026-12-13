using McWod.Core.Dashboard;

namespace McWod.App.Dashboard;

/// <summary>
/// Represents one text line of the dashboard together with its colour tone.
/// </summary>
/// <param name="Text">The text of the line.</param>
/// <param name="Tone">The colour meaning of the line.</param>
public sealed record Line(string Text, Tone Tone = Tone.Normal);
