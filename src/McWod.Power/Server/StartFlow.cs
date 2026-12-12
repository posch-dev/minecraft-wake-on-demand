using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Remote.Backend;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Server;

/// <summary>
/// Runs one boot of the PC and the container, and watches a slow start until it is online or failed.
/// </summary>
internal sealed class StartFlow
{
    /// <summary>
    /// Failure reason for the wake_failed webhook: the PC did not come up after WoL.
    /// </summary>
    public const string FailPc = "PC did not respond";

    /// <summary>
    /// Failure reason for the wake_failed webhook: SSH to the PC failed.
    /// </summary>
    public const string FailSsh = "SSH not reachable";

    // how long a start that lost its ssh connection may still come up by itself
    private const int LateSeconds = 1800;

    private const string FailLists = "whitelist and bans could not be set";
    private const string FailContainer = "container did not start";

    private readonly FlowParts _p;
    private readonly IServerBackend _backend;
    private readonly TimeProvider _time;
    private DateTimeOffset _wakeStart;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartFlow"/> class from the shared flow parts and the container backend.
    /// </summary>
    /// <param name="p">The shared parts every flow needs: config, network, state and helpers.</param>
    /// <param name="backend">The backend that starts the container.</param>
    /// <param name="time">The clock used for timeouts and timestamps.</param>
    public StartFlow(FlowParts p, IServerBackend backend, TimeProvider time)
    {
        _p = p;
        _backend = backend;
        _time = time;
    }

    /// <summary>
    /// Gets or sets a hook run right before every container start, or null when there is nothing to do. The server stays off if the hook throws.
    /// </summary>
    public Func<Task>? BeforeStart { get; set; }

    /// <summary>
    /// Gets or sets a callback run when the wrapper refused a start because there is no world, null = nothing to do.
    /// </summary>
    public Action? NoWorldSeen { get; set; }

    /// <summary>
    /// Gets or sets the player who caused the wake, or null when unknown. It is sent with the webhooks.
    /// </summary>
    public string? By { get; set; }

    /// <summary>
    /// Gets or sets the reason sent with the wake_failed webhook. It is one of the fail texts or the exit reason of the container.
    /// </summary>
    public string Failure { get; set; } = FailContainer;

    /// <summary>
    /// Gets or sets a value indicating whether the wrapper said "no world yet" in this boot.
    /// </summary>
    public bool NoWorldRefused { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the PC was woken for a start that a stop ended before the container ran.
    /// </summary>
    public bool PcUnneeded { get; set; }

    /// <summary>
    /// Marks a boot attempt as started now: starts the cooldown and resets the failure reason.
    /// </summary>
    public void Begin()
    {
        var now = _time.GetUtcNow();
        _p.Backoff.Attempt(now);
        _wakeStart = now;
        Failure = FailContainer;
    }

    /// <summary>
    /// Wakes the PC if needed and starts the container, which needs the gate.
    /// </summary>
    /// <returns>
    /// A task with true when the server is online or a slow start goes on in the background; otherwise, false.
    /// </returns>
    public async Task<bool> BootAsync()
    {
        var t = _p.Cfg.Timeouts;
        var wokePc = !await _p.Net.IsHostUpAsync().ConfigureAwait(false);
        if (!wokePc)
        {
            ServerLog.LogStarting(_p.Log, _p.Cfg.Name);
        }
        else
        {
            _p.State.Set(ServerState.Waking);
            ServerLog.LogSendingWol(_p.Log, _p.Cfg.Name);
            _p.State.Emit("wol_sent", By, null);
            await _p.Net.SendWakeAsync().ConfigureAwait(false);
            if (!await _p.Probe.WaitForAsync(async () => _p.Gate.StopAsked || await _p.Net.IsHostUpAsync().ConfigureAwait(false), t.Boot).ConfigureAwait(false))
            {
                ServerLog.LogTimeout(_p.Log, _p.Cfg.Name, "SSH", t.Boot);
                Failure = FailPc;
                return false;
            }
        }

        if (_p.Gate.StopAsked)
        {
            PcUnneeded = wokePc;
            return false;
        }

        _p.State.Set(ServerState.Starting);
        if (BeforeStart is { } prepare)
        {
            Failure = FailLists;
            await prepare().ConfigureAwait(false);
            Failure = FailContainer;
        }

        if (_p.Gate.StopAsked)
        {
            PcUnneeded = wokePc;
            return false;
        }

        try
        {
            await _backend.StartAsync().ConfigureAwait(false);
        }
        catch (BackendException e) when (e.Message.Contains("no world yet", StringComparison.Ordinal))
        {
            NoWorldRefused = true;
            NoWorldSeen?.Invoke();
            return false;
        }

        var exited = false;
        var online = false;
        var inTime = await _p.Probe.WaitForAsync(async () => (online = await _p.Version.PingAsync().ConfigureAwait(false)) || _p.Gate.StopAsked || (exited = await _p.Probe.ContainerGoneAsync().ConfigureAwait(false)), t.McReady).ConfigureAwait(false);
        if (!online && !exited)
        {
            if (!inTime)
            {
                ServerLog.LogSlowStart(_p.Log, _p.Cfg.Name, t.McReady);
            }

            // also after a stop was asked: it takes over, and if it fails the start goes on
            _ = Task.Run(WatchStartAsync, CancellationToken.None);
            return true;
        }

        if (exited)
        {
            await CleanUpExitedAsync().ConfigureAwait(false);
            return false;
        }

        Started();
        return true;
    }

    /// <summary>
    /// Follows a slow start, and the gate is free between the checks so a stop gets in.
    /// </summary>
    /// <returns>
    /// A task that completes when the state is no longer Starting.
    /// </returns>
    public async Task WatchStartAsync()
    {
        while (_p.State.Current == ServerState.Starting)
        {
            await _p.Probe.PauseAsync().ConfigureAwait(false);
            try
            {
                await RefreshAsync().ConfigureAwait(false);
            }
#pragma warning disable CA1031 // background, anything unexpected must not leave it in Starting for good
            catch (Exception e)
#pragma warning restore CA1031
            {
                ServerLog.LogWakeError(_p.Log, _p.Cfg.Name, e.Message);
            }
        }
    }

    /// <summary>
    /// Follows a start whose ssh connection broke, because the server PC may finish it without us.
    /// </summary>
    /// <returns>
    /// A task that completes when the state is no longer Asleep or the wait is over.
    /// </returns>
    public Task WatchLateAsync() =>
        _p.Probe.WaitForAsync(async () => await RefreshAsync().ConfigureAwait(false) != ServerState.Asleep, LateSeconds);

    /// <summary>
    /// Moves to Online when the status ping answers and to Asleep when the container or PC is off. It is skipped while a wake or stop runs.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with the server state after the check.
    /// </returns>
    public async Task<ServerState> RefreshAsync(CancellationToken ct = default)
    {
        if (!await _p.Gate.TryEnterAsync(ct).ConfigureAwait(false))
        {
            return _p.State.Current;
        }

        try
        {
            if (_p.State.Current == ServerState.Starting)
            {
                await CheckStartAsync().ConfigureAwait(false);
            }
            else if (await _p.Version.PingAsync().ConfigureAwait(false))
            {
                _p.State.Set(ServerState.Online);
            }
            else if (_p.State.Current == ServerState.Online && await _p.Probe.OffAsync().ConfigureAwait(false))
            {
                _p.State.Set(ServerState.Asleep);
            }

            return _p.State.Current;
        }
        finally
        {
            _p.Gate.Release();
        }
    }

    /// <summary>
    /// Takes one look at a slow start, which needs the gate.
    /// </summary>
    /// <returns>
    /// A task with true when the server is online; otherwise, false.
    /// </returns>
    public async Task<bool> CheckStartAsync()
    {
        if (await _p.Version.PingAsync().ConfigureAwait(false))
        {
            Started();
            return true;
        }

        if (await _p.Probe.ContainerGoneAsync().ConfigureAwait(false))
        {
            await CleanUpExitedAsync().ConfigureAwait(false);
            return Fail();
        }

        // PC off for good, not just a missed probe
        if (!await _p.Probe.WaitForAsync(async () => _p.Gate.StopAsked || await _p.Net.IsHostUpAsync().ConfigureAwait(false), _p.Cfg.Timeouts.McReady).ConfigureAwait(false))
        {
            Failure = FailPc;
            return Fail();
        }

        return false;
    }

    /// <summary>
    /// Ends a failed start by going asleep, counting it and sending wake_failed, unless a manual stop ended it.
    /// </summary>
    /// <returns>
    /// Always false, so callers can return it directly.
    /// </returns>
    public bool Fail()
    {
        if (_p.Gate.StopAsked)
        {
            // stopped by hand, not a boot failure: no count, no cooldown, no webhook
            _p.Backoff.Forget();
            _p.State.Set(ServerState.Asleep);
            return false;
        }

        var failures = _p.Backoff.Failed();
        _p.State.Set(ServerState.Asleep);
        ServerLog.LogBackoff(_p.Log, _p.Cfg.Name, failures, (int)Math.Ceiling(_p.Backoff.Remaining.TotalSeconds));
        _p.State.Raise(new WebhookEvent
        {
            Name = "wake_failed",
            Time = _time.GetUtcNow(),
            Reason = Failure,
            Duration = _time.GetUtcNow() - _wakeStart,
            Retry = _p.Backoff.Remaining is { } retry && retry > TimeSpan.Zero ? retry : null,
        });
        return false;
    }

    private void Started()
    {
        _p.Backoff.Succeeded();
        _p.State.Set(ServerState.Online);
        _p.State.Emit("server_online", By, _time.GetUtcNow() - _wakeStart);
    }

    private async Task CleanUpExitedAsync()
    {
        Failure = await _p.Probe.ExitReasonAsync().ConfigureAwait(false);
        ServerLog.LogWakeError(_p.Log, _p.Cfg.Name, Failure);

        // the backup container rides along with the server, stop both
        await _p.Probe.StopQuietlyAsync().ConfigureAwait(false);
    }
}
