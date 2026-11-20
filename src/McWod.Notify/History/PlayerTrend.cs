namespace McWod.Notify.History;

/// <summary>
/// One player in a trend range.
/// </summary>
public sealed class PlayerTrend
{
    /// <summary>
    /// Gets or sets player name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets play time in seconds within the range.
    /// </summary>
    public long Seconds { get; set; }

    /// <summary>
    /// Gets or sets number of sessions that overlap the range.
    /// </summary>
    public int Sessions { get; set; }
}
