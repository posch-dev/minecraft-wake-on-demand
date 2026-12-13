namespace McWod.App.Control;

/// <summary>
/// Represents the reply to props with server.properties and the env.* entries (compose).
/// </summary>
public sealed class PropsReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the map from key to value.
    /// </summary>
    public Dictionary<string, string> Props { get; set; } = [];
}
