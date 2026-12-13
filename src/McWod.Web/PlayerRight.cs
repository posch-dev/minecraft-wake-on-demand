namespace McWod.Web;

/// <summary>
/// Represents one right of a player (whitelist, OP or ban) as the page edits it.
/// </summary>
/// <param name="On">True when the player is on the list; otherwise, false.</param>
/// <param name="Waiting">True when the entry is not in the server's file yet and comes with the next start; otherwise, false.</param>
internal sealed record PlayerRight(bool On, bool Waiting);
