namespace McWod.Notify.History;

/// <summary>
/// One stretch of a player being online.
/// </summary>
public sealed class PlayerSession
{
    /// <summary>
    /// Gets or sets player name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets time the player joined.
    /// </summary>
    public DateTimeOffset Start { get; set; }

    /// <summary>
    /// Gets or sets time the player left, null while still online.
    /// </summary>
    public DateTimeOffset? End { get; set; }
}
