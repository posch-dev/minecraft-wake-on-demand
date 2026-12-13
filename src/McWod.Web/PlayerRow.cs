namespace McWod.Web;

/// <summary>
/// Represents one name on the Players page.
/// </summary>
/// <param name="Name">The player name, spelled as last seen.</param>
/// <param name="Online">True when the player is on the server now; otherwise, false.</param>
/// <param name="Whitelist">The whitelist state of the player.</param>
/// <param name="Op">The operator state of the player.</param>
/// <param name="Ban">The ban state of the player.</param>
/// <param name="Wake">True when the player is on the wake list, false when on the wake blacklist, or null when on neither.</param>
/// <param name="Reason">The ban reason, or null when none was given.</param>
/// <param name="Uuid">The UUID used for the head picture, or null when there is no Mojang account or it is not known yet.</param>
/// <param name="Color">The locator bar colour as #rrggbb, or null when not known yet.</param>
/// <param name="LastSeen">The time of the last join or leave, or null when the player never joined.</param>
/// <param name="Seconds">The play time of closed sessions in seconds.</param>
/// <param name="Sessions">The number of closed sessions.</param>
internal sealed record PlayerRow(string Name, bool Online, PlayerRight Whitelist, PlayerRight Op, PlayerRight Ban, bool? Wake, string? Reason, string? Uuid, string? Color, DateTimeOffset? LastSeen, long Seconds, int Sessions);
