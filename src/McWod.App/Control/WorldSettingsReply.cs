namespace McWod.App.Control;

/// <summary>
/// Represents the reply to world-settings with the game's defaults and what each world has of its own.
/// </summary>
public sealed class WorldSettingsReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the selected world.
    /// </summary>
    public string Current { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets every world. A single entry means there is nothing to pick.
    /// </summary>
    public string[] Worlds { get; set; } = [];

    /// <summary>
    /// Gets or sets the map from setting to the game's default.
    /// </summary>
    public Dictionary<string, string> Defaults { get; set; } = [];

    /// <summary>
    /// Gets or sets the map from world to its own settings and values. Everything else is the default.
    /// </summary>
    public Dictionary<string, Dictionary<string, string>> Own { get; set; } = [];

    /// <summary>
    /// Gets or sets the map from world to its "version" and "type", which is only filled for compose and otherwise empty.
    /// </summary>
    public Dictionary<string, Dictionary<string, string>> Builds { get; set; } = [];
}
