using McWod.Core;
using McWod.Core.Config;
using McWod.Remote.Backend;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Server;

/// <summary>
/// Stops the container and tells whether the PC itself is off; a manual stop ends the wait of a running start.
/// </summary>
internal sealed class StopFlow
{
    private readonly FlowParts _p;
    private readonly IServerBackend _backend;
    private readonly StartFlow _start;

    /// <summary>
    /// Initializes a new instance of the <see cref="StopFlow"/> class from the shared flow parts.
    /// </summary>
    /// <param name="p">The shared parts every flow needs: config, network, state and helpers.</param>
    /// <param name="backend">The backend that stops the container.</param>
    /// <param name="start">The start flow that takes a start back over when the stop fails.</param>
    public StopFlow(FlowParts p, IServerBackend backend, StartFlow start)
    {
        _p = p;
        _backend = backend;
        _start = start;
    }

    /// <summary>
    /// Gets why the last stop failed, null = it worked.
    /// </summary>
    public string? StopError { get; private set; }

    /// <summary>
    /// Stops the container (Online -> Stopping -> Asleep).
    /// </summary>
    /// <param name="cause">The reason for the stop; it picks the webhook event, and a manual stop jumps ahead of a running start.</param>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with true when the server stopped or was not running; otherwise, false.
    /// </returns>
    public async Task<bool> StopAsync(StopCause cause, CancellationToken ct)
    {
        if (_p.State.Uninstalling)
        {
            StopError = "the server is being uninstalled";
            return false;
        }

        await _p.Gate.WaitAsStopAsync(cause == StopCause.Manual, ct).ConfigureAwait(false);
        try
        {
            StopError = null;
            if (await _p.Version.PingAsync().ConfigureAwait(false))
            {
                _p.State.Set(ServerState.Online);
            }
            else if (await _p.Probe.OffAsync().ConfigureAwait(false))
            {
                _p.State.Set(ServerState.Asleep);
                return true;
            }

            var before = _p.State.Current;
            _p.State.Set(ServerState.Stopping);
            try
            {
                await _backend.StopAsync(ct).ConfigureAwait(false);

                // it booted fine to get here, so the next wake (restart) is no boot loop
                _p.Backoff.Forget();
                _p.State.Set(ServerState.Asleep);
                _p.State.Emit(cause == StopCause.Idle ? "server_sleeping" : "server_stopped", cause == StopCause.Schedule ? "schedule" : null, _p.State.LastUptime);
                return true;
            }
            catch (BackendException e)
            {
                ServerLog.LogStopFailed(_p.Log, _p.Cfg.Name, e.Message);
                StopError = e.Message;

                // a late stop (slow save) must not read as asleep while the container still runs
                _p.State.Set(await _p.Version.PingAsync().ConfigureAwait(false) ? ServerState.Online
                    : await _p.Probe.OffAsync().ConfigureAwait(false) ? ServerState.Asleep : before);
                if (_p.State.Current == ServerState.Starting)
                {
                    _ = Task.Run(_start.WatchStartAsync, CancellationToken.None);
                }

                return false;
            }
        }
        finally
        {
            _p.Gate.Release();
        }
    }

    /// <summary>
    /// Asks whether the PC itself is asleep or off, waiting up to 3 s on the probe when it sleeps.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with true when the PC is asleep and no SSH connection is possible; otherwise, false.
    /// </returns>
    public async Task<bool> PcAsleepAsync(CancellationToken ct) =>
        _p.State.Current is ServerState.Asleep or ServerState.Waking && !await _p.Net.IsHostUpAsync(ct).ConfigureAwait(false);
}
