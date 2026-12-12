using McWod.Core;
using McWod.Core.Config;
using McWod.Remote.Ssh;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Server;

/// <summary>
/// Wakes the server or the PC. Parallel callers share one wake, and a PC that is no longer needed is let go.
/// </summary>
internal sealed class WakeFlow
{
    private readonly FlowParts _p;
    private readonly StartFlow _start;
    private int _wakes; // counts every wake of server or PC

    /// <summary>
    /// Initializes a new instance of the <see cref="WakeFlow"/> class from the shared flow parts.
    /// </summary>
    /// <param name="p">The shared parts every flow needs: config, network, state and helpers.</param>
    /// <param name="start">The start flow that performs the boot.</param>
    public WakeFlow(FlowParts p, StartFlow start)
    {
        _p = p;
        _start = start;
    }

    /// <summary>
    /// Gets a value indicating whether the last wake was cut short by a manual stop.
    /// </summary>
    public bool StartStopped { get; private set; }

    /// <summary>
    /// Gets or sets runs when the PC is up that was woken for a start a manual stop ended, not when it was woken again.
    /// </summary>
    public Func<Task>? PcUnneeded { get; set; }

    /// <summary>
    /// Wakes the server, and parallel callers share one wake.
    /// </summary>
    /// <param name="noWorld">A check that returns true when there is no world yet; evaluated under the state lock.</param>
    /// <param name="by">The player who caused the wake; the first caller wins.</param>
    /// <param name="ct">The token that cancels only this caller's wait.</param>
    /// <returns>
    /// A task with true when the server is online; otherwise, false.
    /// </returns>
    public Task<bool> WakeAsync(Func<bool> noWorld, string? by, CancellationToken ct)
    {
        var wake = _p.State.JoinWake(noWorld, state =>
        {
            _start.By = state == ServerState.Starting ? _start.By : by;
            Interlocked.Increment(ref _wakes);

            // Task.Run: events must not fire under the state lock
            return Task.Run(RunWakeAsync, CancellationToken.None);
        });
        return wake is null ? Task.FromResult(false) : wake.WaitAsync(ct);
    }

    /// <summary>
    /// Wakes only the PC, not Minecraft.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with true when the PC came up within the boot timeout; otherwise, false.
    /// </returns>
    public async Task<bool> WakePcAsync(CancellationToken ct)
    {
        Interlocked.Increment(ref _wakes);
        if (await _p.Net.IsHostUpAsync(ct).ConfigureAwait(false))
        {
            return true;
        }

        ServerLog.LogSendingWol(_p.Log, _p.Cfg.Name);
        await _p.Net.SendWakeAsync(ct).ConfigureAwait(false);
        return await _p.Probe.WaitForAsync(() => _p.Net.IsHostUpAsync(ct), _p.Cfg.Timeouts.Boot).ConfigureAwait(false);
    }

    private async Task<bool> TryWakeAsync()
    {
        if (_p.State.Current == ServerState.Starting)
        {
            return await _start.CheckStartAsync().ConfigureAwait(false);
        }

        if (await _p.Version.PingAsync().ConfigureAwait(false))
        {
            _p.State.Set(ServerState.Online);
            return true;
        }

        // still saving or hanging: a start would do nothing
        if (_p.State.Current == ServerState.Online && !await _p.Probe.OffAsync().ConfigureAwait(false))
        {
            return false;
        }

        _p.State.Set(ServerState.Asleep);
        if (_p.Backoff.Remaining is var left && left > TimeSpan.Zero)
        {
            ServerLog.LogCooldown(_p.Log, _p.Cfg.Name, (int)Math.Ceiling(left.TotalSeconds), _p.Backoff.Failures);
            return false;
        }

        _start.Begin();
        _p.State.Emit("wake_started", _start.By, null);

        if (!await _start.BootAsync().ConfigureAwait(false))
        {
            if (_start.NoWorldRefused)
            {
                // not a boot failure: no count, no cooldown, no webhook
                _start.NoWorldRefused = false;
                _p.Backoff.Forget();
                _p.State.Set(ServerState.Asleep);
                return false;
            }

            return _start.Fail();
        }

        return _p.State.Current == ServerState.Online;
    }

    private async Task<bool> RunWakeAsync()
    {
        await _p.Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            return await TryWakeAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // background wake, anything unexpected must not leave the state stuck
        catch (Exception e)
#pragma warning restore CA1031
        {
            ServerLog.LogWakeError(_p.Log, _p.Cfg.Name, e.Message);
            if (e is BackendException { InnerException: SshFailedException })
            {
                _start.Failure = StartFlow.FailSsh;
                if (_p.State.Current == ServerState.Starting)
                {
                    _start.Fail();
                    _ = Task.Run(_start.WatchLateAsync, CancellationToken.None);
                    return false;
                }
            }

            return _start.Fail();
        }
        finally
        {
            StartStopped = _p.Gate.StopAsked && _p.State.Current != ServerState.Online;
            var unneeded = _start.PcUnneeded;
            _start.PcUnneeded = false;
            var wakes = Volatile.Read(ref _wakes);
            _p.Gate.Release();
            _p.State.EndWake();

            if (unneeded)
            {
                _ = Task.Run(() => ReleasePcAsync(wakes), CancellationToken.None);
            }
        }
    }

    private async Task ReleasePcAsync(int wakes)
    {
        bool Woken() => Volatile.Read(ref _wakes) != wakes;
        if (!await _p.Probe.WaitForAsync(async () => Woken() || await _p.Net.IsHostUpAsync().ConfigureAwait(false), _p.Cfg.Timeouts.Boot).ConfigureAwait(false))
        {
            return;
        }

        // the stop itself may still be at work
        await _p.Gate.WaitAsync().ConfigureAwait(false);
        _p.Gate.Release();
        if (!Woken() && _p.State.Current == ServerState.Asleep && PcUnneeded is { } release)
        {
            await release().ConfigureAwait(false);
        }
    }
}
