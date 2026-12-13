using McWod.Core.Events;
using McWod.Notify.History;

namespace McWod.App.Dashboard;

/// <summary>
/// Holds the McWOD events from the history and applies filter and search to them.
/// </summary>
public sealed class LogModel
{
    /// <summary>
    /// Gets the filter names in the order the filter button cycles through them.
    /// </summary>
    public static readonly string[] Filters = ["all", "wake", "state", "player", "deny"];

    private readonly List<LogEntry> _entries = [];

    /// <summary>
    /// Gets all entries, oldest first.
    /// </summary>
    public IReadOnlyList<LogEntry> Entries => _entries;

    /// <summary>
    /// Returns the filter group an event name belongs to.
    /// </summary>
    /// <param name="name">The event name, such as wake_started.</param>
    /// <returns>
    /// The group: wake, deny, player or state.
    /// </returns>
    public static string Group(string name) =>
        name is "wake_suspended" or "wake_resumed" ? "state"
        : name.Contains("denied", StringComparison.Ordinal) || name is "hostname_blocked" or "ip_rate_limited" ? "deny"
        : name.StartsWith("wake_", StringComparison.Ordinal) ? "wake"
        : name.StartsWith("player_", StringComparison.Ordinal) ? "player"
        : "state";

    /// <summary>
    /// Takes over the event history, replacing the entries held so far.
    /// </summary>
    /// <param name="history">The history of events, oldest first.</param>
    public void Load(IReadOnlyList<LogEntry> history)
    {
        _entries.Clear();
        _entries.AddRange(history);
    }

    /// <summary>
    /// Returns the entries the view currently shows, which is also what the export writes.
    /// </summary>
    /// <param name="filter">The filter, one of Filters.</param>
    /// <param name="search">The typed text, matched in text and player without case; empty matches all.</param>
    /// <param name="minLevel">The minimum level, one of LogEvents.Levels; lower levels are hidden.</param>
    /// <param name="source">The event source, one of EventOrigin.Sources.</param>
    /// <param name="from">The oldest time shown, or null for no limit.</param>
    /// <param name="to">The newest time shown, or null for no limit.</param>
    /// <returns>
    /// The matching entries, oldest first.
    /// </returns>
    public IEnumerable<LogEntry> Selected(string filter, string search, string minLevel, string source = "all", DateTimeOffset? from = null, DateTimeOffset? to = null) =>
        _entries
            .Where(e => LogEvents.AtLeast(e.Event, minLevel))
            .Where(e => filter == "all" || Group(e.Event) == filter)
            .Where(e => source == "all" || e.Source == source)
            .Where(e => (from is null || e.Time >= from) && (to is null || e.Time <= to))
            .Where(e => search.Length == 0 || e.Text.Contains(search, StringComparison.OrdinalIgnoreCase) || (e.Player?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
}
