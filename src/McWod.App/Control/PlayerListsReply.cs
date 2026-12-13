namespace McWod.App.Control;

/// <summary>
/// Represents the reply to player-lists with the whitelist, ops and bans of the server.
/// </summary>
public sealed class PlayerListsReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the map from whitelist, ops and bans to the names on them.
    /// </summary>
    public Dictionary<string, string[]> Names { get; set; } = [];

    /// <summary>
    /// Gets or sets the map from list to the +name or -name changes that wait for the next start.
    /// </summary>
    public Dictionary<string, string[]> Waiting { get; set; } = [];

    /// <summary>
    /// Gets or sets the map from banned name to ban reason.
    /// </summary>
    public Dictionary<string, string> Reasons { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the whitelist is switched on. Null means it was never readable.
    /// </summary>
    public bool? WhitelistOn { get; set; }
}
