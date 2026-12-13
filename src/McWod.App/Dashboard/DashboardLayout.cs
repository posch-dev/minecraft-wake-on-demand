namespace McWod.App.Dashboard;

/// <summary>
/// Describes which cards the dashboard shows.
/// </summary>
public enum DashboardLayout
{
    /// <summary>
    /// McWOD is not reachable, so only the headline is shown.
    /// </summary>
    Down,

    /// <summary>
    /// The server is asleep, waking, starting or stopping.
    /// </summary>
    Idle,

    /// <summary>
    /// The server is running.
    /// </summary>
    Online,
}
