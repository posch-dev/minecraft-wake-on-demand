namespace McWod.Notify.History;

/// <summary>
/// One stretch of the server being online.
/// </summary>
public sealed class ServerSession
{
    /// <summary>
    /// Gets or sets time the server came online.
    /// </summary>
    public DateTimeOffset Start { get; set; }

    /// <summary>
    /// Gets or sets time the server went to sleep, stopped or crashed, null while still online.
    /// </summary>
    public DateTimeOffset? End { get; set; }

    /// <summary>
    /// Gets or sets who woke the server (a player or the schedule), null when unknown.
    /// </summary>
    public string? By { get; set; }

    /// <summary>
    /// Gets or sets seconds from wake to online, null when the boot was not measured.
    /// </summary>
    public double? BootSeconds { get; set; }

    /// <summary>
    /// Gets or sets players in this session, name to seconds (filled for the summary only).
    /// </summary>
    public Dictionary<string, long>? Players { get; set; }
}
