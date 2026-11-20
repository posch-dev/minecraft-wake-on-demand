using McWod.Core.Events;

namespace McWod.Notify.History;

/// <summary>
/// Opens and closes player sessions and server uptimes from events and drops old entries.
/// </summary>
internal sealed class HistorySessions
{
    private const int MaxEvents = 5000;
    private static readonly TimeSpan Keep = TimeSpan.FromDays(8);
    private static readonly TimeSpan KeepSessions = TimeSpan.FromDays(35);

    private readonly HistoryData _data;

    /// <summary>
    /// Initializes a new instance of the <see cref="HistorySessions"/> class.
    /// </summary>
    /// <param name="data">History data that is changed in place, caller holds the lock.</param>
    internal HistorySessions(HistoryData data) => _data = data;

    /// <summary>
    /// Updates sessions and uptimes for one event.
    /// </summary>
    /// <param name="e">Event that may start or end a session or uptime.</param>
    /// <param name="t">The time to record as start or end.</param>
    /// <returns>
    /// True when sessions or uptimes changed; otherwise, false.
    /// </returns>
    internal bool Track(WebhookEvent e, DateTimeOffset t)
    {
        switch (e.Name)
        {
            case "server_online":
                CloseServer(t);
                _data.Uptimes.Add(new ServerSession { Start = t, By = e.Who, BootSeconds = e.Duration?.TotalSeconds });
                return true;
            case "server_sleeping" or "server_stopped" or "server_crashed":
                CloseServer(t);
                return true;
            case "player_join" or "player_first_join" when e.Player is not null:
                Join(e.Player, t);
                return true;
            case "player_leave" when e.Player is not null:
                Leave(e.Player, t);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Ends every open session and uptime.
    /// </summary>
    /// <param name="t">Time to set as end of every open entry.</param>
    internal void CloseServer(DateTimeOffset t)
    {
        foreach (var s in _data.Sessions.Where(s => s.End is null).ToList())
        {
            Leave(s.Name, t);
        }

        foreach (var u in _data.Uptimes.Where(u => u.End is null))
        {
            u.End = t;
        }
    }

    /// <summary>
    /// Drops old sessions, uptimes and log entries.
    /// </summary>
    /// <param name="now">Current time, age limits count back from it.</param>
    internal void Prune(DateTimeOffset now)
    {
        var cut = now - Keep;

        // sessions + uptimes feed the month charts
        var cutSessions = now - KeepSessions;
        _data.Sessions.RemoveAll(s => s.End < cutSessions);

        // keep the newest, it is "last session" even after weeks asleep
        var newest = _data.Uptimes.LastOrDefault();
        _data.Uptimes.RemoveAll(u => u.End < cutSessions && u != newest);
        _data.Events.RemoveAll(e => e.Time < cut);
        if (_data.Events.Count > MaxEvents)
        {
            _data.Events.RemoveRange(0, _data.Events.Count - MaxEvents);
        }
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private void Join(string name, DateTimeOffset t)
    {
        if (_data.Sessions.Any(s => s.End is null && Same(s.Name, name)))
        {
            return;
        }

        // watcher started with the server already up: session starts now
        if (_data.Uptimes.LastOrDefault() is not { End: null })
        {
            _data.Uptimes.Add(new ServerSession { Start = t });
        }

        _data.Sessions.Add(new PlayerSession { Name = name, Start = t });
        if (!_data.Players.TryGetValue(name, out var p))
        {
            _data.Players[name] = p = new PlayerTotal { Name = name, FirstSeen = t };
        }

        p.LastSeen = t;
    }

    private void Leave(string name, DateTimeOffset t)
    {
        foreach (var s in _data.Sessions.Where(s => s.End is null && Same(s.Name, name)))
        {
            s.End = t;
            if (_data.Players.TryGetValue(name, out var p))
            {
                p.Sessions++;
                p.Seconds += (long)(t - s.Start).TotalSeconds;
                p.LastSeen = t;
            }
        }
    }
}
