namespace McWod.App.Control;

/// <summary>
/// Represents the reply to gameplay with the settings of a world.
/// </summary>
public sealed class GameplayReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the map from setting to value, where "unavailable" means it is not in this server version.
    /// </summary>
    public Dictionary<string, string> Values { get; set; } = [];

    /// <summary>
    /// Gets or sets the settings saved for the next start. The value shown is the saved one.
    /// </summary>
    public string[] Pending { get; set; } = [];
}
