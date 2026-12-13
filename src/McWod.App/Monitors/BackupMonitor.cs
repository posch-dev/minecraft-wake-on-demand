using McWod.Core;
using McWod.Power.Server;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging;

namespace McWod.App.Monitors;

/// <summary>
/// Watches the automatic backups while the server runs and raises backup_failed when no new archive appeared for three intervals. It also reads the newest archive through weekly.
/// </summary>
public sealed partial class BackupMonitor
{
    private const int StaleIntervals = 3;
    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan CheckEvery = TimeSpan.FromDays(7);

    private readonly BackupAdmin _backups;
    private readonly ServerInstance _server;
    private readonly PlayerTracker _players;
    private readonly TimeProvider _time;
    private readonly ILogger<BackupMonitor> _log;
    private DateTimeOffset? _onlineSince;
    private DateTimeOffset? _lastJoin;
    private bool _staleReported;

    /// <summary>
    /// Initializes a new instance of the <see cref="BackupMonitor"/> class. It needs the backup admin, the server instance and the player tracker, and hooks their events.
    /// </summary>
    /// <param name="backups">The backup admin that reads the backups and reports.</param>
    /// <param name="server">The server instance; the monitor only looks while it is online.</param>
    /// <param name="players">The player tracker, used for the only-if-played case.</param>
    /// <param name="time">The clock, replaced by a fake in tests.</param>
    /// <param name="log">The logger for this class.</param>
    public BackupMonitor(BackupAdmin backups, ServerInstance server, PlayerTracker players, TimeProvider time, ILogger<BackupMonitor> log)
    {
        _backups = backups;
        _server = server;
        _players = players;
        _time = time;
        _log = log;
        server.StateChanged += (_, e) => _onlineSince = e.Current == ServerState.Online ? _time.GetUtcNow() : null;
        players.PlayerJoined += (_, _) => _lastJoin = _time.GetUtcNow();
    }

    /// <summary>
    /// Checks the backups every 15 minutes until cancelled.
    /// </summary>
    /// <param name="ct">The token that cancels the loop.</param>
    /// <returns>
    /// A task that completes when the token is cancelled.
    /// </returns>
    public Task RunAsync(CancellationToken ct) => BackgroundTask.EveryAsync(Tick, _time, () => PollAsync(ct), ct);

    /// <summary>
    /// Looks once at the backups.
    /// </summary>
    /// <param name="ct">The token that cancels the poll.</param>
    /// <returns>
    /// A task that completes when the poll is done.
    /// </returns>
    internal async Task PollAsync(CancellationToken ct)
    {
        if (_server.State != ServerState.Online)
        {
            return;
        }

        BackupOverview o;
        try
        {
            o = await _backups.ListAsync(ct).ConfigureAwait(false);
        }
        catch (BackendException e)
        {
            LogReadFailed(_log, e.Message);
            return;
        }

        var s = o.Settings;
        if (!s.Enabled)
        {
            return;
        }

        var now = _time.GetUtcNow();
        var stale = IsStale(o.Last, s.IntervalHours, s.OnlyIfPlayed, now, out var age);
        if (!stale && _backups.Health is { ProblemSince: { } since } && o.Last > since)
        {
            _backups.Health = _backups.Health with { Problem = null, ProblemSince = null };
        }

        if (stale && !_staleReported)
        {
            _backups.Report("backup_failed", $"no new backup for {(int)age.TotalHours}h");
        }

        _staleReported = stale;
        await CheckNewestAsync(o, now, ct).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Backup look failed: {Reason}")]
    private static partial void LogReadFailed(ILogger logger, string reason);

    // weekly, and only an archive not tested yet
    private async Task CheckNewestAsync(BackupOverview o, DateTimeOffset now, CancellationToken ct)
    {
        var h = _backups.Health;
        if (o.Backups.Count == 0 || now - (h.CheckedAt ?? DateTimeOffset.MinValue) < CheckEvery || o.Backups[^1].File == h.CheckedFile)
        {
            return;
        }

        try
        {
            await _backups.CheckAsync(ct).ConfigureAwait(false);
        }
        catch (BackendException e)
        {
            LogReadFailed(_log, e.Message);
        }
    }

    // shortcut: with only-if-played the clock starts at the last join and needs someone online, mc-backup's own pause is not readable; upgrade if that gives false alarms
    private bool IsStale(DateTimeOffset? last, int intervalHours, bool onlyIfPlayed, DateTimeOffset now, out TimeSpan age)
    {
        _onlineSince ??= now;
        var from = new[] { last, _onlineSince, onlyIfPlayed ? _lastJoin : null }.Max()!.Value;
        age = now - from;
        return (!onlyIfPlayed || _players.Players.Count > 0) && age > TimeSpan.FromHours(StaleIntervals * intervalHours);
    }
}
