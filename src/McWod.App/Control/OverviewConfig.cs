namespace McWod.App.Control;

/// <summary>
/// Describes what plain mcwod found about the config.
/// </summary>
public enum OverviewConfig
{
    /// <summary>
    /// The config is readable and valid.
    /// </summary>
    Ok,

    /// <summary>
    /// There is no config anywhere.
    /// </summary>
    Missing,

    /// <summary>
    /// A config is there, but it is not valid.
    /// </summary>
    Broken,

    /// <summary>
    /// The service is installed, but this user may not read the config or socket.
    /// </summary>
    Unreadable,
}
