namespace McWod.Remote.Backend;

/// <summary>
/// State of the Minecraft container on the server PC.
/// </summary>
public enum ServerStatus
{
    /// <summary>
    /// The container is stopped, the PC itself may still be up.
    /// </summary>
    Stopped,

    /// <summary>
    /// The container is running.
    /// </summary>
    Running,
}
