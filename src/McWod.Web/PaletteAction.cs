namespace McWod.Web;

/// <summary>
/// Represents an action of the palette, with an id as in /api/actions.
/// </summary>
/// <param name="Id">The action name, as in /api/actions.</param>
/// <param name="Label">The label the palette shows.</param>
internal sealed record PaletteAction(string Id, string Label);
