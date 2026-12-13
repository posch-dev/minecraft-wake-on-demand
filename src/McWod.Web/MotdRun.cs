namespace McWod.Web;

/// <summary>
/// Represents a piece of MOTD text in one style, ready to draw.
/// </summary>
/// <param name="Text">The text of the run.</param>
/// <param name="Color">The colour as #rrggbb, or the game's grey when there is no colour code.</param>
/// <param name="Format">The format letters (k l m n o: obfuscated, bold, strike, underline, italic).</param>
internal sealed record MotdRun(string Text, string Color, string Format);
