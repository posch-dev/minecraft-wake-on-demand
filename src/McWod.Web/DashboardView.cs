using McWod.App.Control;
using McWod.App.Dashboard;
using McWod.App.Players;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Notify.History;
using McWod.Players;
using McWod.Worlds.Admin;

namespace McWod.Web;

/// <summary>
/// One "dashboard" frame: what the page shows, plus which actions are locked and why.
/// </summary>
internal sealed class DashboardView
{
    private const int RecentMax = 50;

    /// <summary>
    /// Gets the page layout: down when McWOD itself is not answering, idle when asleep with the steps to wake up, or online.
    /// </summary>
    public DashboardLayout Layout { get; init; }

    /// <summary>
    /// Gets the headline for the down layout.
    /// </summary>
    public Line Head { get; init; } = new(string.Empty);

    /// <summary>
    /// Gets the calm line under the state, such as schedule or auto sleep.
    /// </summary>
    public Line? Sub { get; init; }

    /// <summary>
    /// Gets the warnings that need a look now, worst first as the model gives them.
    /// </summary>
    public IReadOnlyList<Line> Warnings { get; init; } = [];

    /// <summary>
    /// Gets the state, players, wake hold and forced-off window.
    /// </summary>
    public StatusReply? Status { get; init; }

    /// <summary>
    /// Gets the sessions of the last day and week.
    /// </summary>
    public HistorySummary? History { get; init; }

    /// <summary>
    /// Gets who is online, with join time.
    /// </summary>
    public IReadOnlyList<OnlinePlayer> Players { get; init; } = [];

    /// <summary>
    /// Gets the latest McWOD events, newest first.
    /// </summary>
    public IReadOnlyList<RecentEvent> Recent { get; init; } = [];

    /// <summary>
    /// Gets the time of the newest backup_done event; null means none was seen.
    /// </summary>
    public DateTimeOffset? LastBackup { get; init; }

    /// <summary>
    /// Gets the server load; null while asleep or not read yet.
    /// </summary>
    public ServerStats? Stats { get; init; }

    /// <summary>
    /// Gets the last TPS readings.
    /// </summary>
    public IReadOnlyList<double> TpsHistory { get; init; } = [];

    /// <summary>
    /// Gets the last MSPT readings.
    /// </summary>
    public IReadOnlyList<double> MsptHistory { get; init; } = [];

    /// <summary>
    /// Gets the maximum player count; null means not known.
    /// </summary>
    public int? MaxPlayers { get; init; }

    /// <summary>
    /// Gets the locked actions mapped to the reason, unlocked ones are left out.
    /// </summary>
    public IReadOnlyDictionary<string, string> Locked { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets the wake hold choices, mapped from label to minutes.
    /// </summary>
    public IReadOnlyDictionary<string, int> HoldChoices { get; init; } = new Dictionary<string, int>();

    /// <summary>
    /// Gets a value indicating whether auto sleep is on, so the Sleep button makes sense.
    /// </summary>
    public bool AutoSleep { get; init; }

    /// <summary>
    /// Gets a value indicating whether players are sent on to the server (transfer) instead of going through the proxy.
    /// </summary>
    public bool Transfer { get; init; }

    /// <summary>
    /// Assembles the dashboard payload from the latest data and the live server section.
    /// </summary>
    /// <param name="s">The latest dashboard data.</param>
    /// <param name="sc">The live server section of the config.</param>
    /// <param name="now">The current time.</param>
    /// <param name="details">The colour and UUID per online player name, or null when none are known.</param>
    /// <returns>
    /// The assembled dashboard view.
    /// </returns>
    public static DashboardView Build(DashboardSnapshot s, ServerConfig sc, DateTimeOffset now, IReadOnlyDictionary<string, PlayerDetail>? details = null)
    {
        var m = DashboardModel.Build(s, sc, now);
        return new DashboardView
        {
            Layout = m.Layout,
            Head = m.Head,
            Sub = m.Sub,
            Warnings = [.. m.Warnings.Select(w => w with { Text = w.Text[2..] })],
            Status = s.Status,
            History = s.History,
            Players = [.. (s.Status?.Players ?? []).Select(n => Online(n, s.Events, details?.GetValueOrDefault(n)))],
            Recent = [.. s.Events.Reverse().Where(e => LogEvents.AtLeast(e.Event, "info")).Take(RecentMax).Select(e => new RecentEvent(e.Time, e.Event, e.Text, DashboardModel.ToneOf(e)))],
            LastBackup = s.Events.Where(e => e.Event == "backup_done").Select(e => (DateTimeOffset?)e.Time).DefaultIfEmpty().Max(),
            Stats = s.Stats,
            TpsHistory = s.TpsHistory,
            MsptHistory = s.MsptHistory,
            MaxPlayers = s.Props is not null && s.Props.TryGetValue("max-players", out var mp) && int.TryParse(mp, out var n) ? n : null,
            AutoSleep = sc.Sleep.Enabled,
            Transfer = s.Props?.GetValueOrDefault(Gameplay.AcceptsTransfers) == "true",
            Locked = DashboardActions.LockedFor(s.Status),
            HoldChoices = HoldLengths.Minutes.ToDictionary(HoldLengths.Label),
        };
    }

    private static OnlinePlayer Online(string name, IReadOnlyList<LogEntry> events, PlayerDetail? detail)
    {
        var join = DashboardModel.JoinOf(events, name);
        return new OnlinePlayer(name, join?.Time, join?.Event == "player_first_join", PlayerNames.IsAccount(detail?.Uuid) ? detail!.Uuid : null, detail?.Color);
    }
}
