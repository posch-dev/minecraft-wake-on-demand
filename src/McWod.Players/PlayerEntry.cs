using McWod.Notify.History;

namespace McWod.Players;

/// <summary>
/// Represents one name in the Players tab together with what the server and McWOD know about it.
/// </summary>
/// <param name="Name">The player name, spelled as last seen.</param>
/// <param name="Online">True when the player is on the server now; otherwise, false.</param>
/// <param name="Whitelisted">True when the player is listed in whitelist.json; otherwise, false.</param>
/// <param name="Op">True when the player is listed in ops.json; otherwise, false.</param>
/// <param name="Banned">True when the player is listed in banned-players.json; otherwise, false.</param>
/// <param name="Total">The all-time play total, or null when the player never joined.</param>
public sealed record PlayerEntry(string Name, bool Online, bool Whitelisted, bool Op, bool Banned, PlayerTotal? Total);
