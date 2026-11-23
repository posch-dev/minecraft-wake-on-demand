namespace McWod.Players;

/// <summary>
/// Holds the details about a player that the player lists do not contain.
/// </summary>
/// <param name="Name">The name of the player the details belong to.</param>
/// <param name="Color">The locator bar colour as #rrggbb, also computed for versions before the bar (1.21.6), or null when the UUID is not known yet.</param>
/// <param name="Reason">The ban reason, or null when none was given or the player is not banned.</param>
/// <param name="Uuid">The UUID as the server has it, or null when not known yet.</param>
public sealed record PlayerDetail(string Name, string? Color, string? Reason, string? Uuid = null);
