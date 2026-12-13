namespace McWod.Web;

/// <summary>
/// Represents the body of POST /api/players/action, one change to a player.
/// </summary>
internal sealed class PlayerAction
{
    /// <summary>
    /// Gets or sets the action to run: whitelist-add, whitelist-remove, op, deop, ban, pardon, kick, wake-yes, wake-no or wake-default.
    /// </summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the player the action applies to.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the reason for a ban. Empty means no reason, and other actions ignore it.
    /// </summary>
    public string Reason { get; set; } = string.Empty;
}
