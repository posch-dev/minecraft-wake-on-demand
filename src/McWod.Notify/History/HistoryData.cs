namespace McWod.Notify.History;

/// <summary>
/// Content of history.json: sessions, uptimes, event log and per-player totals. Events are kept for a shorter time than sessions and uptimes.
/// </summary>
public sealed class HistoryData
{
    /// <summary>
    /// Gets or sets time of the last write, used to close sessions left open by a crash.
    /// </summary>
    public DateTimeOffset Saved { get; set; }

    /// <summary>
    /// Gets or sets player online stretches, an open one has no end.
    /// </summary>
    public List<PlayerSession> Sessions { get; set; } = [];

    /// <summary>
    /// Gets or sets server online stretches, oldest first, the open one has no end.
    /// </summary>
    public List<ServerSession> Uptimes { get; set; } = [];

    /// <summary>
    /// Gets or sets log entries, oldest first.
    /// </summary>
    public List<LogEntry> Events { get; set; } = [];

    /// <summary>
    /// Gets or sets all-time totals per player, keyed by player name (case-insensitive).
    /// </summary>
    public Dictionary<string, PlayerTotal> Players { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
