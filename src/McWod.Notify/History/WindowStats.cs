namespace McWod.Notify.History;

/// <summary>
/// Numbers for one time window (last day or last 7 days).
/// </summary>
public sealed class WindowStats
{
    /// <summary>
    /// Gets or sets seconds the server was online in the window.
    /// </summary>
    public long OnlineSeconds { get; set; }

    /// <summary>
    /// Gets or sets number of wake attempts started in the window.
    /// </summary>
    public int Wakes { get; set; }

    /// <summary>
    /// Gets or sets number of wakes refused by the wake list or the schedule.
    /// </summary>
    public int Denied { get; set; }

    /// <summary>
    /// Gets or sets number of wakes where the server did not come online.
    /// </summary>
    public int Failed { get; set; }

    /// <summary>
    /// Gets or sets highest number of players online at the same time.
    /// </summary>
    public int Peak { get; set; }

    /// <summary>
    /// Gets or sets online seconds per bucket, oldest first (day: 24 x 1 h, week: 7 x 24 h).
    /// </summary>
    public long[] OnlineBuckets { get; set; } = [];

    /// <summary>
    /// Gets or sets highest number of players at once per bucket, oldest first.
    /// </summary>
    public int[] PeakBuckets { get; set; } = [];

    /// <summary>
    /// Gets or sets play seconds per player name in the window.
    /// </summary>
    public Dictionary<string, long> PlayerSeconds { get; set; } = [];
}
