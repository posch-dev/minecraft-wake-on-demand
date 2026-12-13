using McWod.Notify.History;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to events with the log, oldest first.
/// </summary>
public sealed class EventsReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the log entries.
    /// </summary>
    public List<LogEntry> Events { get; set; } = [];
}
