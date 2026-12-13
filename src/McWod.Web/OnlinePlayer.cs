namespace McWod.Web;

/// <summary>
/// Represents a player who is on the server now.
/// </summary>
/// <param name="Name">The player name.</param>
/// <param name="Since">The join time, or null when the join is not in the recent events.</param>
/// <param name="New">True when this is the first join ever; otherwise, false.</param>
/// <param name="Uuid">The UUID used for the head, or null when there is no Mojang account or it is not known yet.</param>
/// <param name="Color">The locator bar colour as #rrggbb, or null when not known yet.</param>
internal sealed record OnlinePlayer(string Name, DateTimeOffset? Since, bool New, string? Uuid, string? Color);
