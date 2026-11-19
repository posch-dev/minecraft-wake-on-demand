namespace McWod.Core.Config;

/// <summary>
/// Settings of the local control socket the command line uses to talk to the running service.
/// </summary>
public sealed class ControlConfig
{
    /// <summary>
    /// Gets or sets unix socket path, empty = platform default.
    /// </summary>
    public string Socket { get; set; } = string.Empty;
}
