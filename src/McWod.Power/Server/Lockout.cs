using McWod.Core;

namespace McWod.Power.Server;

/// <summary>
/// Locks every start out while a restore, a world switch or an uninstall runs.
/// </summary>
internal sealed class Lockout
{
    private readonly InstanceState _state;
    private readonly OpGate _gate;
    private readonly VersionCheck _version;

    /// <summary>
    /// Initializes a new instance of the <see cref="Lockout"/> class.
    /// </summary>
    /// <param name="state">The state shared with the other parts; it holds the lockout flags.</param>
    /// <param name="gate">The gate that allows one wake or stop at a time.</param>
    /// <param name="version">The status ping that tells whether Minecraft answers and learns its version.</param>
    public Lockout(InstanceState state, OpGate gate, VersionCheck version)
    {
        _state = state;
        _gate = gate;
        _version = version;
    }

    /// <summary>
    /// Runs a restore or a world switch with every start locked out until it ends.
    /// </summary>
    /// <param name="restore">The restore or switch operation to run.</param>
    /// <param name="ct">The token that cancels the wait for a running stop.</param>
    /// <returns>
    /// A task with the result of the restore operation.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the server runs or starts, or another restore runs.</exception>
    public async Task<string> RestoreAsync(Func<Task<string>> restore, CancellationToken ct)
    {
        _state.BeginLockout(uninstall: false);
        try
        {
            await _gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (await _version.PingAsync().ConfigureAwait(false))
                {
                    _state.Set(ServerState.Online);
                    throw new BackendException("stop the server first");
                }

                return await restore().ConfigureAwait(false);
            }
            finally
            {
                _gate.Release();
            }
        }
        finally
        {
            _state.EndLockout(uninstall: false);
        }
    }

    /// <summary>
    /// Cleans the server PC with everything else locked out, and the lock stays when the cleanup worked.
    /// </summary>
    /// <param name="run">The server PC operation that stops the server itself.</param>
    /// <returns>
    /// A task that completes when the operation has finished; the lock stays when it worked.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the server starts or a restore runs.</exception>
    public async Task UninstallAsync(Func<Task> run)
    {
        _state.BeginLockout(uninstall: true);
        var ok = false;
        try
        {
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                await run().ConfigureAwait(false);
                ok = true;
            }
            finally
            {
                await StoppedOutsideAsync().ConfigureAwait(false);
                _gate.Release();
            }
        }
        finally
        {
            if (!ok)
            {
                _state.EndLockout(uninstall: true);
            }
        }
    }

    // the wrapper stopped it, without this the next check calls it a crash
    private async Task StoppedOutsideAsync()
    {
        if (_state.Current == ServerState.Online && !await _version.PingAsync().ConfigureAwait(false))
        {
            _state.Set(ServerState.Stopping);
            _state.Set(ServerState.Asleep);
            _state.Emit("server_stopped", null, _state.LastUptime);
        }
    }
}
