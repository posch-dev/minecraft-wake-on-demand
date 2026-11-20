namespace McWod.Notify.History;

/// <summary>
/// Holds the numbers for the web charts: uptime buckets, play time per player and a weekday by hour heat map.
/// </summary>
public sealed class HistoryTrend
{
    /// <summary>
    /// Gets or sets requested range: day, week or month.
    /// </summary>
    public string Range { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets start of the first bucket (UTC offset kept), the range ends at the time of the request.
    /// </summary>
    public DateTimeOffset From { get; set; }

    /// <summary>
    /// Gets or sets length of one bucket in seconds.
    /// </summary>
    public long BucketSeconds { get; set; }

    /// <summary>
    /// Gets or sets server online seconds per bucket, oldest first.
    /// </summary>
    public long[] OnlineBuckets { get; set; } = [];

    /// <summary>
    /// Gets or sets wakes per bucket (server came up with a measured boot).
    /// </summary>
    public int[] WakeBuckets { get; set; } = [];

    /// <summary>
    /// Gets or sets server online seconds in the range.
    /// </summary>
    public long OnlineSeconds { get; set; }

    /// <summary>
    /// Gets or sets wakes in the range.
    /// </summary>
    public int Wakes { get; set; }

    /// <summary>
    /// Gets or sets asleep seconds since the first record (or range start), vs. running all the time.
    /// </summary>
    public long SavedSeconds { get; set; }

    /// <summary>
    /// Gets or sets saved energy in kWh from the asleep time, null when no power draw is configured.
    /// </summary>
    public double? SavedKwh { get; set; }

    /// <summary>
    /// Gets or sets play time per player, most first.
    /// </summary>
    public List<PlayerTrend> Players { get; set; } = [];

    /// <summary>
    /// Gets or sets player sessions clipped to the range, for the timeline.
    /// </summary>
    public List<PlayerSession> Sessions { get; set; } = [];

    /// <summary>
    /// Gets or sets play seconds per weekday x hour (server local time), index = weekday * 24 + hour, Monday = 0.
    /// </summary>
    public long[] Heat { get; set; } = [];
}
