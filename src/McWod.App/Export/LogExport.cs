using System.Globalization;
using System.Text;
using McWod.Core.Events;
using McWod.Notify.History;

namespace McWod.App.Export;

/// <summary>
/// Turns the log or the console into plain text for a file.
/// </summary>
public static class LogExport
{
    /// <summary>
    /// Returns the file name for an export, stamped with the local time.
    /// </summary>
    /// <param name="kind">The kind of export, log or console.</param>
    /// <param name="now">The time of the export.</param>
    /// <returns>
    /// The file name, like mcwod-log-20261211-123000.log.
    /// </returns>
    public static string FileName(string kind, DateTimeOffset now) =>
        $"mcwod-{kind}-{now.ToLocalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.log";

    /// <summary>
    /// Returns the words for the "Contents" header line that describe the current view.
    /// </summary>
    /// <param name="all">True for the whole history without a filter.</param>
    /// <param name="filter">The filter by kind of event.</param>
    /// <param name="level">The lowest level that is shown.</param>
    /// <param name="search">The search text, empty for none.</param>
    /// <param name="source">The source of the events: cli, web, auto or all.</param>
    /// <param name="from">The oldest time that is shown, or null when there is no limit.</param>
    /// <param name="to">The newest time that is shown, or null when there is no limit.</param>
    /// <returns>
    /// The description of the view.
    /// </returns>
    public static string ViewText(bool all, string filter, string level, string search, string source = "all", DateTimeOffset? from = null, DateTimeOffset? to = null) =>
        all ? "all events"
        : $"filter {filter}, level {level}{(search.Length > 0 ? $", search \"{search}\"" : string.Empty)}{(source != "all" ? $", source {source}" : string.Empty)}{Span(from, to)}";

    /// <summary>
    /// Formats log events, one per line, as date time [LEVEL] text.
    /// </summary>
    /// <param name="entries">The log entries, oldest first.</param>
    /// <param name="head">The header and censor, or null when there is no header and no censoring.</param>
    /// <returns>
    /// The text of the file.
    /// </returns>
    public static string Log(IEnumerable<LogEntry> entries, ExportHead? head) =>
        Compose(entries.Select(e => $"{e.Time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} [{LogEvents.Level(e.Event).ToUpperInvariant()}] {e.Text}"), head);

    /// <summary>
    /// Formats console lines as they are, because the server stamps time and level itself.
    /// </summary>
    /// <param name="lines">The console lines, oldest first.</param>
    /// <param name="head">The header and censor, or null when there is no header and no censoring.</param>
    /// <returns>
    /// The text of the file.
    /// </returns>
    public static string Console(IEnumerable<string> lines, ExportHead? head) => Compose(lines, head);

    private static string Span(DateTimeOffset? from, DateTimeOffset? to) =>
        from is null && to is null ? string.Empty
        : $", {(from is { } f ? "from " + f.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : string.Empty)}{(from is not null && to is not null ? " " : string.Empty)}{(to is { } t ? "to " + t.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : string.Empty)}";

    private static string Compose(IEnumerable<string> lines, ExportHead? head)
    {
        var sb = new StringBuilder();
        if (head is not null)
        {
            head.Lines.ToList().ForEach(l => sb.Append(l).Append('\n'));
            lines = lines.Select(head.Censor.Apply);
        }

        lines.ToList().ForEach(l => sb.Append(l).Append('\n'));
        return sb.ToString();
    }
}
