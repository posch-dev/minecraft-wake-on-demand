using McWod.Core.Events;
using McWod.Core.History;
using Microsoft.Extensions.Logging;

namespace McWod.Notify.History;

/// <summary>
/// Keeps sessions, players and the event log in history.json and serves them to dashboard, charts and log view. Thread-safe.
/// </summary>
public sealed class HistoryStore
{
    private static readonly HashSet<string> Fields = new(WebhookText.DefaultFields.Append("version"), StringComparer.Ordinal);

    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly HistoryData _data;
    private readonly HistoryFile _file;
    private readonly HistorySessions _sessions;
    private readonly HistoryStats _stats;

    /// <summary>
    /// Initializes a new instance of the <see cref="HistoryStore"/> class.
    /// </summary>
    /// <param name="path">History file, or null to keep the history in memory only.</param>
    /// <param name="time">Clock for timestamps and the time zone of the heat map.</param>
    /// <param name="log">Logger for file problems.</param>
    public HistoryStore(string? path, TimeProvider time, ILogger<HistoryStore> log)
    {
        _time = time;
        _file = new HistoryFile(path, log);
        _data = _file.Load() ?? new HistoryData();
        _data.Players = new(_data.Players, StringComparer.OrdinalIgnoreCase);
        _sessions = new HistorySessions(_data);
        _stats = new HistoryStats(_data, time.LocalTimeZone);

        // shortcut: crash end = last save, sessions can come out a bit short
        _sessions.CloseServer(_data.Saved);
    }

    /// <summary>
    /// Raised after an event was added to the log, not for events below the minimum level.
    /// </summary>
    public event EventHandler<LogEntry>? Logged;

    /// <summary>
    /// Gets or sets lowest level that goes into the log (log.level), sessions are tracked anyway.
    /// </summary>
    public string MinLevel { get; set; } = "info";

    /// <summary>
    /// Takes one McWOD event, adds it to the log if it passes the level, updates sessions and saves.
    /// </summary>
    /// <param name="e">Event from server, proxy, tracker or schedule, a default time is replaced by now.</param>
    public void Record(WebhookEvent e)
    {
        var t = e.Time == default ? _time.GetUtcNow() : e.Time;
        var entry = new LogEntry { Time = t, Event = e.Name, Player = e.Player, Text = WebhookText.IsEvent(e.Name) ? WebhookText.Message(e, Fields) : LogEvents.Text(e), Source = EventOrigin.Name };
        var keep = LogEvents.AtLeast(e.Name, MinLevel);
        bool changed;
        lock (_lock)
        {
            if (keep)
            {
                _data.Events.Add(entry);
            }

            changed = _sessions.Track(e, t) | keep;
            _sessions.Prune(t);
        }

        // below the level and no session change: no write (sd card)
        if (!changed)
        {
            return;
        }

        Save();
        if (keep)
        {
            Logged?.Invoke(this, entry);
        }
    }

    /// <summary>
    /// Closes all open sessions and uptimes at the current time and saves, which is meant for shutdown.
    /// </summary>
    public void CloseOpen()
    {
        lock (_lock)
        {
            _sessions.CloseServer(_time.GetUtcNow());
        }

        Save();
    }

    /// <summary>
    /// Returns the newest log entries.
    /// </summary>
    /// <param name="max">The maximum number of entries to return.</param>
    /// <returns>
    /// A copy of the entries, oldest first.
    /// </returns>
    public List<LogEntry> Recent(int max)
    {
        lock (_lock)
        {
            return [.. _data.Events.TakeLast(max)];
        }
    }

    /// <summary>
    /// Returns the newest server session, the last day (hourly), the last 7 days (daily) and the all-time players.
    /// </summary>
    /// <returns>
    /// A summary of the history for the dashboard.
    /// </returns>
    public HistorySummary Summary()
    {
        var now = _time.GetUtcNow();
        lock (_lock)
        {
            return _stats.Summary(now);
        }
    }

    /// <summary>
    /// Returns the buckets, per-player play time and heat map for the web charts.
    /// </summary>
    /// <param name="range">Trend range: day, week or month.</param>
    /// <param name="watts">Server power draw in watts, 0 = unknown (no kWh).</param>
    /// <returns>
    /// The trend data, or null for an unknown range.
    /// </returns>
    public HistoryTrend? Trend(string range, int watts)
    {
        var now = _time.GetUtcNow();
        lock (_lock)
        {
            return _stats.Trend(range, watts, now);
        }
    }

    /// <summary>
    /// Returns a light version of <see cref="Summary"/> that runs on every ping showing a variable.
    /// </summary>
    /// <returns>
    /// Values for the MOTD variables, copies that do not change later.
    /// </returns>
    public MotdHistory ForMotd()
    {
        var now = _time.GetUtcNow();
        lock (_lock)
        {
            return _stats.ForMotd(now);
        }
    }

    private void Save()
    {
        lock (_lock)
        {
            _data.Saved = _time.GetUtcNow();
            _file.Save(_data);
        }
    }
}
