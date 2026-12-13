namespace McWod.App.Look;

/// <summary>
/// Represents a piece of MOTD or console text in one style. Color is a hex value like #AAAAAA, and empty means the page default.
/// </summary>
/// <param name="Text">The text of the run.</param>
/// <param name="Color">The hex colour such as #AAAAAA, or empty for the page default.</param>
/// <param name="Format">The format letters from k, l, m, n and o, sorted.</param>
public sealed record StyledRun(string Text, string Color, string Format);
