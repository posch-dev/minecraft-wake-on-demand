namespace McWod.Web;

/// <summary>
/// Represents one item of the symbol picker.
/// </summary>
/// <param name="Id">The item identifier, which is also the address of its picture.</param>
/// <param name="Label">The display name of the item.</param>
/// <param name="Group">The heading the item is listed under.</param>
/// <param name="Family">The family that variants of one thing share, or null when the item stands alone.</param>
/// <param name="Texture">True when the item's picture is loaded; otherwise, false.</param>
internal sealed record WorldItemView(string Id, string Label, string Group, string? Family, bool Texture);
