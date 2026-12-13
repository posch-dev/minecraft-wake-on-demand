using McWod.Core.Config;
using McWod.Core.Dashboard;
using McWod.Core.Sleep;
using McWod.Notify.History;

namespace McWod.App.Dashboard;

/// <summary>
/// Holds the dashboard content as text, built from a snapshot without any UI so it can be tested.
/// </summary>
public sealed class DashboardModel
{
    private readonly List<Line> warnings = [];

    private DashboardModel(DashboardLayout layout, Line head, Line? sub)
    {
        Layout = layout;
        Head = head;
        Sub = sub;
    }

    /// <summary>
    /// Gets the cards to show.
    /// </summary>
    public DashboardLayout Layout { get; }

    /// <summary>
    /// Gets the headline, for example "● ONLINE  1h 12m · woken by LPmitKev".
    /// </summary>
    public Line Head { get; }

    /// <summary>
    /// Gets the calm second line under the headline (schedule, auto sleep), or null when there is none.
    /// </summary>
    public Line? Sub { get; }

    /// <summary>
    /// Gets what needs a look right now (wake suspended, boot failures, backup, disk), one line each.
    /// </summary>
    public IReadOnlyList<Line> Warnings => warnings;

    /// <summary>
    /// Turns the raw data and server section into the display texts of the dashboard.
    /// </summary>
    /// <param name="s">The dashboard data snapshot.</param>
    /// <param name="sc">The server section of the configuration.</param>
    /// <param name="now">The current time.</param>
    /// <returns>
    /// The model built from the snapshot.
    /// </returns>
    public static DashboardModel Build(DashboardSnapshot s, ServerConfig sc, DateTimeOffset now)
    {
        if (!s.Connected || s.Status is null)
        {
            return new DashboardModel(
                DashboardLayout.Down,
                new Line("✗ McWOD is not running", Tone.Bad),
                new Line("No answer from the service" + (s.Error is null ? string.Empty : $" ({s.Error})") + ". Start it, this view reconnects by itself.", Tone.Muted));
        }

        var state = s.Status.State ?? "asleep";
        var m = state == "online" ? Online(s, sc, now) : Idle(s, sc, state, now);
        if (s.Status.WakeSuspendedUntil is { } hold && hold > now)
        {
            m.Warn($"Wake suspended until {hold.ToLocalTime():HH:mm}", Tone.Warn);
        }

        if (s.Status.Failures > 0)
        {
            m.Warn($"Boot failures in a row: {s.Status.Failures}" + (s.Status.CooldownSeconds > 0 ? $", cooldown {s.Status.CooldownSeconds}s" : string.Empty), Tone.Warn);
        }

        if (s.Status.BackupProblem is { } problem)
        {
            m.Warn($"Backup problem: {problem}", Tone.Bad);
        }

        if (s.Status.DiskProblem is { } disk)
        {
            m.Warn($"Disk low: {disk}", Tone.Warn);
        }

        if (s.Status.UpdateVersion is { } update)
        {
            m.Warn($"Update v{update} available" + (s.Status.UpdateMajor == true ? ", a new major version, start it on the McWOD page" : string.Empty), Tone.Warn);
        }

        if (s.Status.UpdateFailed == true && s.Status.UpdateResult is { } failed)
        {
            m.Warn(failed, Tone.Warn);
        }

        if (s.Status.WrapperProblem is { } wrapper)
        {
            m.Warn($"Server PC script: {wrapper}", Tone.Warn);
        }

        return m;
    }

    /// <summary>
    /// Returns the latest join of a player, or null when the events hold none.
    /// </summary>
    /// <param name="events">The McWOD events, oldest first.</param>
    /// <param name="name">The player name.</param>
    /// <returns>
    /// The join event of the player, or null when there is none.
    /// </returns>
    public static LogEntry? JoinOf(IEnumerable<LogEntry> events, string name) =>
        events.LastOrDefault(e => e.Player == name && e.Event is "player_join" or "player_first_join");

    /// <summary>
    /// Returns the colour tone of an event line.
    /// </summary>
    /// <param name="e">The log event.</param>
    /// <returns>
    /// The tone of the event.
    /// </returns>
    public static Tone ToneOf(LogEntry e) => e.Event switch
    {
        "wake_failed" or "server_crashed" or "dyndns_failed" or "backup_failed" or "change_failed" => Tone.Bad,
        var n when n.Contains("denied", StringComparison.Ordinal) || n is "hostname_blocked" or "ip_rate_limited" or "disk_low" => Tone.Warn,
        "server_online" or "player_join" or "player_first_join" => Tone.Good,
        _ => Tone.Normal,
    };

    private static DashboardModel Online(DashboardSnapshot s, ServerConfig sc, DateTimeOffset now)
    {
        var open = s.History?.LastSession is { End: null } l ? l : null;
        var head = "● ONLINE" + (open is null ? string.Empty : "  " + Fmt.Duration(now - open.Start) + (open.By is { Length: > 0 } by ? " · woken by " + by : string.Empty));
        var sub = !sc.Sleep.Enabled ? "auto sleep is off"
            : s.Status!.Players is { Length: > 0 } ? "auto sleep waits while players are on"
            : $"auto sleep after {sc.Sleep.IdleMinutes} min while empty";
        return new DashboardModel(DashboardLayout.Online, new Line(head, Tone.Good), new Line(sub, Tone.Muted));
    }

    private static DashboardModel Idle(DashboardSnapshot s, ServerConfig sc, string state, DateTimeOffset now)
    {
        var (text, tone) = state switch
        {
            "waking" => ("▲ WAKING", Tone.Warn),
            "starting" => ("▲ STARTING", Tone.Warn),
            "stopping" => ("■ STOPPING", Tone.Warn),
            _ => ("○ ASLEEP", Tone.Normal),
        };
        if (state == "asleep" && s.History?.LastSession is { End: { } end })
        {
            text += "  since " + Fmt.Duration(now - end);
        }

        var sub = state switch
        {
            "waking" => "WoL sent, waiting for the PC",
            "starting" => "container started, waiting for Minecraft",
            "stopping" => "stopping the server",
            _ => Schedule(sc, now),
        };
        return new DashboardModel(DashboardLayout.Idle, new Line(text, tone), sub is null ? null : new Line(sub, Tone.Muted));
    }

    // "forced on Fri 18:00 · off window 23:00–07:00"
    private static string? Schedule(ServerConfig sc, DateTimeOffset now)
    {
        var local = now.LocalDateTime;
        var parts = new List<string>();
        if (ScheduleWindows.ActiveEnd(sc.Schedules, "off", local) is { } offEnd)
        {
            parts.Add($"forced off until {offEnd:HH:mm}");
        }
        else if (ScheduleWindows.Until(sc.Schedules, "on", local) is { } until)
        {
            parts.Add(until == TimeSpan.Zero ? $"forced on until {ScheduleWindows.ActiveEnd(sc.Schedules, "on", local):HH:mm}" : "forced on " + Fmt.When(now + until, now));
        }

        if (sc.Schedules.FirstOrDefault(x => x.Mode == "off") is { } off)
        {
            parts.Add($"off window {off.From}–{off.To}");
        }

        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    private void Warn(string text, Tone tone) => warnings.Add(new Line((tone == Tone.Bad ? "✗ " : "⚠ ") + text, tone));
}
