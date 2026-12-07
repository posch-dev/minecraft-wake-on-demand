namespace McWod.Look.Items;

/// <summary>
/// Represents a Minecraft item that a world can have as its symbol.
/// </summary>
/// <param name="Id">The texture file name in the client jar, without the .png extension.</param>
/// <param name="Label">The display name of the item.</param>
/// <param name="Group">The heading under which the item is listed in the picker.</param>
/// <param name="Family">The family name shared by variants of one item, or null when the item stands alone.</param>
public sealed record WorldItem(string Id, string Label, string Group, string? Family);
