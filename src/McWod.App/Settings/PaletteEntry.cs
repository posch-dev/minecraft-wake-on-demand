namespace McWod.App.Settings;

/// <summary>
/// One setting in the web search palette, with its page, field and group title.
/// </summary>
/// <param name="Page">The page id (server, look, backups or mcwod).</param>
/// <param name="Id">The field id.</param>
/// <param name="Label">The field name.</param>
/// <param name="Group">The title of its tile.</param>
/// <param name="World">The world it is edited for, or null when it covers the whole server or only one world exists.</param>
/// <param name="Game">True when the field is on the Game settings, whatever page it came from; otherwise, false.</param>
public sealed record PaletteEntry(string Page, string Id, string Label, string Group, string? World = null, bool Game = false);
