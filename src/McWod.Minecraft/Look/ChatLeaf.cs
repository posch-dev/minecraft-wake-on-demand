using System.Text.Json;

namespace McWod.Minecraft.Look;

/// <summary>
/// One piece of chat text with what it inherited.
/// </summary>
/// <param name="Text">The text content.</param>
/// <param name="Color">The color as written (name or #rrggbb), or null for none.</param>
/// <param name="Format">The format letters from k l m n o, sorted.</param>
/// <param name="Extras">Every other field (click, hover, ...) as raw JSON, including inherited ones.</param>
internal sealed record ChatLeaf(string Text, string? Color, string Format, IReadOnlyDictionary<string, JsonElement> Extras);
