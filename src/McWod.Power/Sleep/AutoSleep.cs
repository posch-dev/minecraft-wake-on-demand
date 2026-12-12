using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Sleep;
using McWod.Power.Server;
using McWod.Remote.Backend;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Sleep;

/// <summary>
/// Stops or suspends the server when it is empty for idle_minutes or in a forced-off window, and wakes it in forced-on windows.
/// </summary>
public sealed partial class AutoSleep
{
    private const int CountdownSeconds = 10;
    private const int MaxWakeTries = 3;
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WarnLead = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan LoginGrace = TimeSpan.FromMinutes(2);

    private readonly ServerInstance _server;
    private readonly IServerBackend _backend;
    private readonly TimeProvider _time;
    private readonly ILogger<AutoSleep> _log;
    private readonly object _lock = new();
    private DateTimeOffset? _emptySince;
    private bool _graceUsed;
    private bool _warned;
    private DateTimeOffset _offRetryAt;
    private int _wakeTries;
    private CancellationTokenSource? _backupWait;

    /// <summary>
    /// Initializes a new instance of the <see cref="AutoSleep"/> class. Hooks the tracker events and the state changes.
    /// </summary>
    /// <param name="server">The instance to stop or suspend, and to wake in forced-on windows.</param>
    /// <param name="backend">The backend that suspends the PC and runs the chat say command over RCON.</param>
    /// <param name="players">The tracker whose empty, join and login events drive the idle timer.</param>
    /// <param name="time">The clock, replaced by a fake in tests.</param>
    /// <param name="log">The logger for this part's state and failure messages.</param>
    public AutoSleep(ServerInstance server, IServerBackend backend, PlayerTracker players, TimeProvider time, ILogger<AutoSleep> log)
    {
        _server = server;
        _backend = backend;
        _time = time;
        _log = log;
        players.ServerEmpty += (_, _) => SetEmpty(_time.GetUtcNow());
        players.PlayerJoined += (_, _) => SetEmpty(null);
        players.LoginSeen += (_, _) => GrantGrace();

        server.PcUnneeded = () => _server.Config.Sleep is { Enabled: true, Mode: "suspend" } ? SuspendAsync(CancellationToken.None) : Task.CompletedTask;

        // someone woke the server while we wait for the backup: no suspend
        server.StateChanged += (_, e) =>
        {
            if (e.Current is ServerState.Waking or ServerState.Starting)
            {
                _backupWait?.Cancel();
            }
        };
    }

    /// <summary>
    /// Gets or sets a hook run after every stop, such as a backup of the stopped world. Errors are logged and never stop the sleep.
    /// </summary>
    public Func<CancellationToken, Task>? AfterStop { get; set; }

    /// <summary>
    /// Checks every 5 seconds until cancelled.
    /// </summary>
    /// <param name="ct">The token that stops the check loop.</param>
    /// <returns>
    /// A task that completes when the token is cancelled.
    /// </returns>
    public async Task RunAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(Tick, _time);
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                await CheckAsync(ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // shutdown
        }
    }

    /// <summary>
    /// Runs a Runs a 10 s countdown in the game chat, shared by forced-off and restart.
    /// </summary>
    /// <param name="what">What happens next, such as "goes to sleep" or "restarts"; it goes into the chat message.</param>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task that completes after the last second of the countdown.
    /// </returns>
    public async Task CountdownAsync(string what, CancellationToken ct)
    {
        for (var n = CountdownSeconds; n > 0; n--)
        {
            await SayAsync($"McWOD: server {what} in {n} s", ct).ConfigureAwait(false);
            await Task.Delay(TimeSpan.FromSeconds(1), _time, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Stops the server and then, in suspend mode, waits for the backup if wanted and suspends the PC, also for a manual sleep.
    /// </summary>
    /// <param name="cause">The reason for the stop; it picks the webhook event.</param>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with true when the stop worked; otherwise, false.
    /// </returns>
    public async Task<bool> SleepAsync(StopCause cause, CancellationToken ct)
    {
        if (!await _server.StopAsync(cause, ct).ConfigureAwait(false))
        {
            // failed, try again after another idle period
            SetEmpty(_time.GetUtcNow());
            return false;
        }

        SetEmpty(null);
        var sleep = _server.Config.Sleep;
        if (sleep.Mode != "suspend")
        {
            // nothing to wait for, the backup just runs on
            if (AfterStop is { } backup)
            {
                _ = Task.Run(() => RunBackupAsync(backup, CancellationToken.None), CancellationToken.None);
            }

            return true;
        }

        await SuspendAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Runs one check and sleeps if the server was idle long enough.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task that completes after the check and any sleep it started.
    /// </returns>
    internal async Task CheckAsync(CancellationToken ct)
    {
        if (_server.State != ServerState.Online)
        {
            SetEmpty(null);
            _warned = false;
            await KeepAwakeAsync(ct).ConfigureAwait(false);
            return;
        }

        _wakeTries = 0;
        var cfg = _server.Config;
        var local = _time.GetLocalNow().DateTime;

        // forced start in this off window: no warning, no countdown, idle sleep still applies
        var off = _server.ForcedStartRunning() ? null : ScheduleWindows.Until(cfg.Schedules, "off", local);
        if (off == TimeSpan.Zero)
        {
            // stop failed before: wait an idle period, no chat spam every 15 s
            if (_time.GetUtcNow() < _offRetryAt)
            {
                return;
            }

            await ScheduledOffAsync(ct).ConfigureAwait(false);
            return;
        }

        await WarnAsync(off, ct).ConfigureAwait(false);

        if (ScheduleWindows.Until(cfg.Schedules, "on", local) == TimeSpan.Zero)
        {
            return;
        }

        if (IdleLongEnough(cfg.Sleep))
        {
            LogIdle(_log, cfg.Sleep.IdleMinutes);
            await SleepAsync(StopCause.Idle, ct).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Empty for {Minutes} min, going to sleep")]
    private static partial void LogIdle(ILogger logger, int minutes);

    [LoggerMessage(Level = LogLevel.Information, Message = "Forced-on window, server not online, waking (try {Try}/{Max})")]
    private static partial void LogKeepAwake(ILogger logger, int @try, int max);

    [LoggerMessage(Level = LogLevel.Error, Message = "Forced-on window: server still not online after {Max} tries, giving up until the window is over")]
    private static partial void LogGaveUp(ILogger logger, int max);

    [LoggerMessage(Level = LogLevel.Information, Message = "Forced-off window, counting down")]
    private static partial void LogScheduled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Chat message failed: {Reason}")]
    private static partial void LogSayFailed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Suspend failed: {Reason}")]
    private static partial void LogSuspendFailed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Backup after stop failed: {Reason}")]
    private static partial void LogAfterStopFailed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "wait_for_backup is off, suspending without a backup")]
    private static partial void LogNoWait(ILogger logger);

    // once per window, with the real time left even when we start late
    private async Task WarnAsync(TimeSpan? off, CancellationToken ct)
    {
        if (off is not { } left || left > WarnLead)
        {
            _warned = false;
        }
        else if (!_warned)
        {
            _warned = true;
            await SayAsync($"McWOD: server goes to sleep in {Math.Ceiling(left.TotalMinutes)} min (schedule)", ct).ConfigureAwait(false);
        }
    }

    private bool IdleLongEnough(SleepConfig sleep)
    {
        DateTimeOffset? since;
        lock (_lock)
        {
            since = _emptySince;
        }

        return sleep.Enabled && since is not null && _time.GetUtcNow() - since >= TimeSpan.FromMinutes(sleep.IdleMinutes);
    }

    // forced on: server not online -> wake it, give up after 3 fails in a row (reset when online or window over)
    private async Task KeepAwakeAsync(CancellationToken ct)
    {
        var cfg = _server.Config;
        var local = _time.GetLocalNow().DateTime;
        if (ScheduleWindows.Until(cfg.Schedules, "on", local) != TimeSpan.Zero || _server.ForcedOffUntil() is not null || _server.NoWorld)
        {
            _wakeTries = 0;
            return;
        }

        // busy, restoring or in backoff = not a new try
        if (_wakeTries >= MaxWakeTries || _server.Restoring || _server.State != ServerState.Asleep || _server.CooldownRemaining > TimeSpan.Zero)
        {
            return;
        }

        _wakeTries++;
        LogKeepAwake(_log, _wakeTries, MaxWakeTries);
        if (!await _server.WakeAsync(ct: ct).ConfigureAwait(false) && _wakeTries >= MaxWakeTries)
        {
            LogGaveUp(_log, MaxWakeTries);
        }
    }

    private async Task ScheduledOffAsync(CancellationToken ct)
    {
        _warned = false;
        LogScheduled(_log);
        await CountdownAsync("goes to sleep", ct).ConfigureAwait(false);
        if (!await SleepAsync(StopCause.Schedule, ct).ConfigureAwait(false))
        {
            _offRetryAt = _time.GetUtcNow().AddMinutes(_server.Config.Sleep.IdleMinutes);
        }
    }

    private async Task SayAsync(string text, CancellationToken ct)
    {
        try
        {
            await _backend.RconAsync("say " + text, ct).ConfigureAwait(false);
        }
        catch (BackendException e)
        {
            LogSayFailed(_log, e.Message);
        }
    }

    // waits for the backup if wanted, then suspends the PC
    private async Task SuspendAsync(CancellationToken ct)
    {
        if (!_server.Config.Sleep.WaitForBackup)
        {
            LogNoWait(_log);
        }
        else if (AfterStop is { } backup && !await WaitForBackupAsync(backup, ct).ConfigureAwait(false))
        {
            return;
        }

        // started right after the stop, the PC has to stay up for it
        if (_server.Restoring)
        {
            return;
        }

        try
        {
            await _backend.SuspendAsync(ct).ConfigureAwait(false);
        }
        catch (BackendException e)
        {
            LogSuspendFailed(_log, e.Message);
        }
    }

    // false = woken meanwhile, the backup runs on and the PC stays up
    private async Task<bool> WaitForBackupAsync(Func<CancellationToken, Task> backup, CancellationToken ct)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _backupWait = wait;
        try
        {
            await RunBackupAsync(backup, wait.Token).ConfigureAwait(false);
            return !wait.IsCancellationRequested && _server.State == ServerState.Asleep;
        }
        finally
        {
            _backupWait = null;
        }
    }

    private async Task RunBackupAsync(Func<CancellationToken, Task> backup, CancellationToken ct)
    {
        try
        {
            await backup(ct).ConfigureAwait(false);
        }
        catch (BackendException e)
        {
            LogAfterStopFailed(_log, e.Message);
        }
        catch (OperationCanceledException)
        {
            // woken or shutdown, the backup goes on
        }
    }

    private void SetEmpty(DateTimeOffset? at)
    {
        lock (_lock)
        {
            _emptySince = at;
            if (at is null)
            {
                _graceUsed = false;
            }
        }
    }

    // a fresh joiner gets at least LoginGrace before the idle stop, once per empty phase so retries cannot hold the server awake
    private void GrantGrace()
    {
        lock (_lock)
        {
            var latest = _time.GetUtcNow() + LoginGrace - TimeSpan.FromMinutes(_server.Config.Sleep.IdleMinutes);
            if (!_graceUsed && _emptySince < latest)
            {
                _emptySince = latest;
                _graceUsed = true;
            }
        }
    }
}
