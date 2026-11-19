namespace McWod.Core.Look;

/// <summary>
/// State of the server that decides which badge is drawn on the icon.
/// </summary>
public enum IconState
{
    /// <summary>
    /// Badge for a sleeping server.
    /// </summary>
    Asleep,

    /// <summary>
    /// Badge for a server that is waking or starting.
    /// </summary>
    Waking,

    /// <summary>
    /// Badge for a running server.
    /// </summary>
    Online,
}
