namespace McWod.Power.Server;

/// <summary>
/// Why a stop was asked, which picks the webhook event.
/// </summary>
public enum StopCause
{
    /// <summary>
    /// The stop came from the mcwod stop command.
    /// </summary>
    Manual,

    /// <summary>
    /// The server was empty long enough, or the mcwod sleep command ran.
    /// </summary>
    Idle,

    /// <summary>
    /// The stop came from a forced-off window.
    /// </summary>
    Schedule,
}
