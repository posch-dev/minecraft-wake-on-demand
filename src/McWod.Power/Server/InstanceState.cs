using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Server;

/// <summary>
/// Holds the state that all parts of one server share under one lock. This covers the state machine, the start lockout and the running wake.
/// </summary>
internal sealed class InstanceState
{
    private readonly ServerConfig _cfg;
    private readonly TimeProvider _time;
    private readonly ILogger _log;
    private readonly Action<ServerStateChangedEventArgs> _changed;
    private readonly Action<WebhookEvent> _notable;
    private readonly Lock _lock = new();

    private ServerState _state = ServerState.Asleep;
    private DateTimeOffset? _onlineSince;
    private TimeSpan? _lastUptime;
    private bool _restoring;
    private bool _uninstalling;
    private Task<bool>? _wake;

    /// <summary>
    /// Initializes a new instance of the <see cref="InstanceState"/> class. Starts as Asleep.
    /// </summary>
    /// <param name="cfg">The server config, used only for its name in log and error messages.</param>
    /// <param name="time">The time source for timestamps and deadlines.</param>
    /// <param name="log">The logger for this part's state and failure messages.</param>
    /// <param name="changed">The callback that receives every real state change, called outside the lock.</param>
    /// <param name="notable">The callback that receives every webhook event, called outside the lock.</param>
    public InstanceState(ServerConfig cfg, TimeProvider time, ILogger log, Action<ServerStateChangedEventArgs> changed, Action<WebhookEvent> notable)
    {
        _cfg = cfg;
        _time = time;
        _log = log;
        _changed = changed;
        _notable = notable;
    }

    /// <summary>
    /// Gets the current state of the server.
    /// </summary>
    public ServerState Current
    {
        get
        {
            lock (_lock)
            {
                return _state;
            }
        }
    }

    /// <summary>
    /// Gets the time the server went online, null = not online.
    /// </summary>
    public DateTimeOffset? OnlineSince
    {
        get
        {
            lock (_lock)
            {
                return _onlineSince;
            }
        }
    }

    /// <summary>
    /// Gets uptime of the last online phase, null = none.
    /// </summary>
    public TimeSpan? LastUptime => _lastUptime;

    /// <summary>
    /// Gets a value indicating whether a restore or uninstall locks every start out.
    /// </summary>
    public bool Restoring
    {
        get
        {
            lock (_lock)
            {
                return _restoring;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether an uninstall runs or is done.
    /// </summary>
    public bool Uninstalling
    {
        get
        {
            lock (_lock)
            {
                return _uninstalling;
            }
        }
    }

    /// <summary>
    /// Joins the running wake or starts a new one.
    /// </summary>
    /// <param name="noWorld">A check that returns true when there is no world, so nothing new starts; evaluated under the lock.</param>
    /// <param name="start">The function that starts a wake from the given state; runs under the lock.</param>
    /// <returns>
    /// The wake task, or null when the instance is locked out.
    /// </returns>
    public Task<bool>? JoinWake(Func<bool> noWorld, Func<ServerState, Task<bool>> start)
    {
        lock (_lock)
        {
            if (_restoring || (_wake is null && noWorld()))
            {
                return null;
            }

            return _wake ??= start(_state);
        }
    }

    /// <summary>
    /// Clears the running wake so the next join can start a new one.
    /// </summary>
    public void EndWake()
    {
        lock (_lock)
        {
            _wake = null;
        }
    }

    /// <summary>
    /// Locks every start out for a restore or uninstall.
    /// </summary>
    /// <param name="uninstall">True to also block stop and sleep.</param>
    /// <exception cref="BackendException">Thrown when the server runs or starts, or another restore runs.</exception>
    public void BeginLockout(bool uninstall)
    {
        lock (_lock)
        {
            if (_restoring || _wake is not null || _state == ServerState.Starting)
            {
                throw new BackendException(_restoring ? ServerInstance.RestoreRuns : "the server is starting, stop it first");
            }

            _restoring = true;
            _uninstalling |= uninstall;
        }
    }

    /// <summary>
    /// Ends the lockout.
    /// </summary>
    /// <param name="uninstall">True to end the uninstall lock too.</param>
    public void EndLockout(bool uninstall)
    {
        lock (_lock)
        {
            _restoring = false;
            _uninstalling &= !uninstall;
        }
    }

    /// <summary>
    /// Locks the server so that nothing wakes or stops it anymore.
    /// </summary>
    public void LockForUninstall()
    {
        lock (_lock)
        {
            _restoring = _uninstalling = true;
        }
    }

    /// <summary>
    /// Changes the state, which is the only place where it changes. A move from online to asleep reads as a crash.
    /// </summary>
    /// <param name="next">The state to move to; it must be allowed from the current one.</param>
    /// <exception cref="InvalidOperationException">Thrown when the transition from the current state is not allowed.</exception>
    public void Set(ServerState next)
    {
        ServerState prev;
        TimeSpan? uptime = null;
        lock (_lock)
        {
            prev = _state;
            if (prev == next)
            {
                return;
            }

            if (!Allowed(prev, next))
            {
                throw new InvalidOperationException($"{_cfg.Name}: {prev} -> {next} not allowed");
            }

            _state = next;
            var now = _time.GetUtcNow();
            if (next == ServerState.Online)
            {
                _onlineSince ??= now;
            }
            else if (next == ServerState.Asleep)
            {
                uptime = _lastUptime = _onlineSince is { } since ? now - since : null;
                _onlineSince = null;
            }
        }

        ServerLog.LogState(_log, _cfg.Name, prev, next);
        _changed(new ServerStateChangedEventArgs(prev, next));

        // online -> asleep without a stop of ours
        if (prev == ServerState.Online && next == ServerState.Asleep)
        {
            Emit("server_crashed", null, uptime);
        }
    }

    /// <summary>
    /// Sends a plain webhook event.
    /// </summary>
    /// <param name="name">The webhook event name, such as server_stopped.</param>
    /// <param name="who">The player or cause, or null when there is none.</param>
    /// <param name="duration">How long it lasted, or null when not applicable.</param>
    public void Emit(string name, string? who, TimeSpan? duration) =>
        _notable(new WebhookEvent { Name = name, Time = _time.GetUtcNow(), Who = who, Duration = duration });

    /// <summary>
    /// Sends a finished webhook event.
    /// </summary>
    /// <param name="e">The fully built webhook event, sent as it is.</param>
    public void Raise(WebhookEvent e) => _notable(e);

    private static bool Allowed(ServerState from, ServerState to) => (from, to) switch
    {
        (ServerState.Asleep, ServerState.Waking or ServerState.Starting or ServerState.Online or ServerState.Stopping) => true,
        (ServerState.Waking, ServerState.Starting or ServerState.Asleep) => true,
        (ServerState.Starting, ServerState.Online or ServerState.Asleep or ServerState.Stopping) => true,
        (ServerState.Online, ServerState.Stopping or ServerState.Asleep) => true,
        (ServerState.Stopping, ServerState.Asleep or ServerState.Online or ServerState.Starting) => true,
        _ => false,
    };
}
