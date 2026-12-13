namespace McWod.Web;

/// <summary>
/// Answers GET /api/worlds/items with what a world can have as its symbol.
/// </summary>
/// <param name="Logo">True when the Minecraft logo for the master is loaded; otherwise, false.</param>
/// <param name="Items">The items in the order of the picker.</param>
/// <param name="Suggest">A random item no world has, or null when all are taken.</param>
internal sealed record WorldItemsView(bool Logo, WorldItemView[] Items, string? Suggest);
