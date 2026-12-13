namespace McWod.App.Uninstall;

/// <summary>
/// Describes where an uninstall is. Written in lowercase on the wire.
/// </summary>
public enum UninstallPhase
{
    /// <summary>
    /// No uninstall was started.
    /// </summary>
    Idle,

    /// <summary>
    /// The server PC is being cleaned.
    /// </summary>
    Server,

    /// <summary>
    /// The server PC is done, and McWOD removes itself here and is gone any moment.
    /// </summary>
    Device,

    /// <summary>
    /// The server PC is done, and the rest here needs a hand as described in the manual text.
    /// </summary>
    Manual,

    /// <summary>
    /// The uninstall stopped with a reason, and a new start goes on from there.
    /// </summary>
    Failed,
}
