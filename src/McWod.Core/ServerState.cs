namespace McWod.Core;

/// <summary>
/// Where a server is in its wake/sleep cycle.
/// </summary>
public enum ServerState
{
    /// <summary>
    /// MC not running (PC may be up or asleep).
    /// </summary>
    Asleep,

    /// <summary>
    /// The PC was sent a wake-on-LAN packet and the service waits for SSH to answer.
    /// </summary>
    Waking,

    /// <summary>
    /// Container started, waiting for MC status.
    /// </summary>
    Starting,

    /// <summary>
    /// The Minecraft server answers status pings.
    /// </summary>
    Online,

    /// <summary>
    /// The container is being stopped and the PC is not yet asleep.
    /// </summary>
    Stopping,
}
