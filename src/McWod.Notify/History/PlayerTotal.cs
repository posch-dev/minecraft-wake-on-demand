namespace McWod.Notify.History;

/// <summary>
/// All-time numbers of one player.
/// </summary>
public sealed class PlayerTotal
{
    /// <summary>
    /// Gets or sets player name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets time of the first join ever recorded.
    /// </summary>
    public DateTimeOffset FirstSeen { get; set; }

    /// <summary>
    /// Gets or sets time of the latest join or leave.
    /// </summary>
    public DateTimeOffset LastSeen { get; set; }

    /// <summary>
    /// Gets or sets number of finished sessions, an open one is not counted.
    /// </summary>
    public int Sessions { get; set; }

    /// <summary>
    /// Gets or sets play time in seconds of finished sessions, an open one is not counted.
    /// </summary>
    public long Seconds { get; set; }
}
