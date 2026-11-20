using McWod.Core.History;

namespace McWod.Notify.History;

/// <summary>
/// One McWOD event as shown in the log and stored in history.json.
/// </summary>
public sealed class LogEntry
{
    private string _source = "auto";

    /// <summary>
    /// Gets or sets time of the event (UTC).
    /// </summary>
    public DateTimeOffset Time { get; set; }

    /// <summary>
    /// Gets or sets event name such as wake_started, log-only events included.
    /// </summary>
    public string Event { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets player the event is about, null for events without a player.
    /// </summary>
    public string? Player { get; set; }

    /// <summary>
    /// Gets or sets who asked: cli, web or auto (older entries have none = auto, tui = cli).
    /// </summary>
    public string Source { get => _source; set => _source = EventOrigin.Normalize(value); }

    /// <summary>
    /// Gets or sets readable line for the log view, never contains an IP address.
    /// </summary>
    public string Text { get; set; } = string.Empty;
}
