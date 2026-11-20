namespace McWod.Notify.History;

/// <summary>
/// Holds the dashboard numbers: last session, last day, last 7 days and all-time players.
/// </summary>
public sealed class HistorySummary
{
    /// <summary>
    /// Gets or sets newest server session with its players, null = none yet.
    /// </summary>
    public ServerSession? LastSession { get; set; }

    /// <summary>
    /// Gets or sets numbers for the last 24 hours in hourly buckets.
    /// </summary>
    public WindowStats Day { get; set; } = new();

    /// <summary>
    /// Gets or sets numbers for the last 7 days in daily buckets.
    /// </summary>
    public WindowStats Week { get; set; } = new();

    /// <summary>
    /// Gets or sets all-time per player, most played first.
    /// </summary>
    public List<PlayerTotal> Players { get; set; } = [];
}
