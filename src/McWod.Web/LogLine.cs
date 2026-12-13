using McWod.App.Dashboard;
using McWod.Core.Events;
using McWod.Notify.History;

namespace McWod.Web;

/// <summary>
/// One log row: the event plus what the filter, level and icon column need.
/// </summary>
/// <param name="Time">The time of the event.</param>
/// <param name="Event">The event name, such as wake_started.</param>
/// <param name="Player">The player the event is about, or null when there is none.</param>
/// <param name="Text">The readable text of the line.</param>
/// <param name="Group">The filter group: wake, state, player or deny.</param>
/// <param name="Symbol">The symbol of the event.</param>
/// <param name="Level">The log level: debug, info, warning or error.</param>
/// <param name="Source">The origin of the request: cli, web or auto.</param>
internal sealed record LogLine(DateTimeOffset Time, string Event, string? Player, string Text, string Group, string Symbol, string Level, string Source)
{
    /// <summary>
    /// Creates a row from a history entry and adds group, symbol and level.
    /// </summary>
    /// <param name="e">The history entry to convert.</param>
    /// <returns>
    /// The log row for the entry.
    /// </returns>
    public static LogLine From(LogEntry e) => new(e.Time, e.Event, e.Player, e.Text, LogModel.Group(e.Event), LogEvents.Symbol(e.Event), LogEvents.Level(e.Event), e.Source);
}
