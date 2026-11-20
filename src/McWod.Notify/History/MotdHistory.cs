namespace McWod.Notify.History;

/// <summary>
/// Holds the history values behind the MOTD variables, where null means there is no such data yet.
/// </summary>
public sealed record MotdHistory
{
    /// <summary>
    /// Gets how long the server ran the last time it was online and ended, null if none ended yet.
    /// </summary>
    public TimeSpan? LastRun { get; init; }

    /// <summary>
    /// Gets time the last finished run ended (server went to sleep), null if none ended yet.
    /// </summary>
    public DateTimeOffset? AsleepSince { get; init; }

    /// <summary>
    /// Gets who woke the newest run (player, schedule), null when unknown.
    /// </summary>
    public string? WokenBy { get; init; }

    /// <summary>
    /// Gets seconds the newest run with a measured boot needed to come online, null if never measured.
    /// </summary>
    public double? BootSeconds { get; init; }

    /// <summary>
    /// Gets player with the newest join or leave, null if nobody was seen.
    /// </summary>
    public string? LastPlayer { get; init; }

    /// <summary>
    /// Gets time of that newest join or leave.
    /// </summary>
    public DateTimeOffset? LastSeen { get; init; }

    /// <summary>
    /// Gets player with the most total play time, open sessions included.
    /// </summary>
    public string? TopPlayer { get; init; }

    /// <summary>
    /// Gets number of wakes in the last 7 days, same counting as the week chart.
    /// </summary>
    public int WakesWeek { get; init; }

    /// <summary>
    /// Gets seconds the server was asleep in the last 30 days, same counting as the month chart.
    /// </summary>
    public long SavedSeconds { get; init; }
}
