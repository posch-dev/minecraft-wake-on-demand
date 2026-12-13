using McWod.App.Dashboard;
using McWod.Notify.History;

namespace McWod.App.Control;

/// <summary>
/// Represents one line pushed to a client after subscribe.
/// </summary>
public sealed class ControlEvent
{
    /// <summary>
    /// Gets or sets the event kind: state, player_joined, player_left, server_empty, server_full or log, and console or console_end after console.
    /// </summary>
    public string Event { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the player name for join and leave events.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the state before the change, for state events.
    /// </summary>
    public string? Previous { get; set; }

    /// <summary>
    /// Gets or sets the state now, for state events.
    /// </summary>
    public string? Current { get; set; }

    /// <summary>
    /// Gets or sets the log entry carried by a log event. Null means another event kind.
    /// </summary>
    public LogEntry? Log { get; set; }

    /// <summary>
    /// Gets or sets the console line, or why the console ended.
    /// </summary>
    public string? Line { get; set; }
}
