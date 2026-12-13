using McWod.Notify.History;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to trend, carrying the chart numbers for one range.
/// </summary>
public sealed class TrendReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the rising or falling figures of the history for the trend display.
    /// </summary>
    public HistoryTrend? Trend { get; set; }
}
