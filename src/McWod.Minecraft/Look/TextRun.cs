namespace McWod.Minecraft.Look;

/// <summary>
/// A piece of MOTD text in one style, with an optional color and format codes.
/// </summary>
/// <param name="Text">The text content.</param>
/// <param name="Color">The chat color name, or null for the default.</param>
/// <param name="Format">The format letters from k l m n o (obfuscated, bold, strikethrough, underline, italic), sorted.</param>
public sealed record TextRun(string Text, string? Color, string Format);
