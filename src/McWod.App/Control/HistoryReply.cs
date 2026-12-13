using McWod.Notify.History;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to history with sessions, last day and week.
/// </summary>
public sealed class HistoryReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the aggregated uptime and player history of the server.
    /// </summary>
    public HistorySummary? History { get; set; }
}
