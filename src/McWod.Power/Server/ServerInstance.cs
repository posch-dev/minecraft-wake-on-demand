using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Minecraft.Server;
using McWod.Remote.Backend;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Server;

/// <summary>
/// Represents one Minecraft server as a facade over state, wake, stop, lockout, cooldown, backoff and the learned version.
/// </summary>
public sealed class ServerInstance
{
    /// <summary>
    /// The refusal message used while a restore runs.
    /// </summary>
    public const string RestoreRuns = "wait for the restore";

    private readonly InstanceState _state;
    private readonly VersionCheck _version;
    private readonly WakeBackoff _backoff;
    private readonly OffWindow _offWindow;
    private readonly StartFlow _start;
    private readonly WakeFlow _wake;
    private readonly StopFlow _stop;
    private readonly Lockout _lockout;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerInstance"/> class. Loads the version cache and the saved wake suspension.
    /// </summary>
    /// <param name="cfg">The validated server config.</param>
    /// <param name="backend">The backend that starts and stops the container.</param>
    /// <param name="net">The network access that sends Wake-on-LAN and probes the PC and Minecraft.</param>
    /// <param name="time">The clock, replaced by a fake in tests.</param>
    /// <param name="log">The logger for state changes and failures.</param>
    /// <param name="versionCachePath">The JSON file for the learned version, or null to keep it in memory only.</param>
    /// <param name="suspendPath">The file for the wake suspension, or null to keep it in memory only.</param>
    public ServerInstance(
        ServerConfig cfg, IServerBackend backend, IServerNetwork net, TimeProvider time, ILogger<ServerInstance> log, string? versionCachePath = null, string? suspendPath = null)
    {
        Config = cfg;
        _version = new VersionCheck(cfg, net, log, versionCachePath);
        _state = new InstanceState(cfg, time, log, e => StateChanged?.Invoke(this, e), e => Notable?.Invoke(this, e));
        _backoff = new WakeBackoff(cfg, time);
        _offWindow = new OffWindow(cfg, time);
        var gate = new OpGate();
        var probe = new ServerProbe(cfg, backend, net, time, log);
        var parts = new FlowParts(cfg, net, _state, gate, _version, _backoff, probe, log);
        _start = new StartFlow(parts, backend, time);
        _wake = new WakeFlow(parts, _start);
        _stop = new StopFlow(parts, backend, _start);
        _lockout = new Lockout(_state, gate, _version);
        Status = new StatusCache(net, time);
        WakeSuspension = new WakeSuspension(time, suspendPath);
        WakeSuspension.Notable += (_, e) => Notable?.Invoke(this, e);
    }

    /// <summary>
    /// Raised after every real state change, outside the lock; the args carry the old and new state.
    /// </summary>
    public event EventHandler<ServerStateChangedEventArgs>? StateChanged;

    /// <summary>
    /// Raised for every webhook event, outside the lock: wake_started, server_online, wake_failed, server_sleeping, server_stopped, server_crashed, wake_suspended, wake_resumed.
    /// </summary>
    public event EventHandler<WebhookEvent>? Notable;

    /// <summary>
    /// Gets or sets a callback that tells whether the server has a world, returning null when that is not read yet.
    /// </summary>
    public Func<bool?>? HasWorld { get; set; }

    /// <summary>
    /// Gets or sets a callback run when the wrapper refused a start because there is no world, null = nothing to do.
    /// </summary>
    public Action? NoWorldSeen
    {
        get => _start.NoWorldSeen;
        set => _start.NoWorldSeen = value;
    }

    /// <summary>
    /// Gets a value indicating whether the server has no world yet, so nothing starts it. An unknown state (never read) does not count.
    /// </summary>
    public bool NoWorld => HasWorld?.Invoke() == false;

    /// <summary>
    /// Gets or sets a hook run right before every start of the container, or null when there is nothing to do. The server stays off if the hook throws.
    /// </summary>
    public Func<Task>? BeforeStart
    {
        get => _start.BeforeStart;
        set => _start.BeforeStart = value;
    }

    /// <summary>
    /// Gets the suspension that stops joins from waking the server while it runs (control still wakes it).
    /// </summary>
    public WakeSuspension WakeSuspension { get; }

    /// <summary>
    /// Gets the server's name from its config, used in logs and messages.
    /// </summary>
    public string Name => Config.Name;

    /// <summary>
    /// Gets its config (ip, port, motd).
    /// </summary>
    public ServerConfig Config { get; }

    /// <summary>
    /// Gets the current state of the server.
    /// </summary>
    public ServerState State => _state.Current;

    /// <summary>
    /// Gets online since, null = not online.
    /// </summary>
    public DateTimeOffset? OnlineSince => _state.OnlineSince;

    /// <summary>
    /// Gets a value indicating whether a world restore runs, nothing starts the server meanwhile.
    /// </summary>
    public bool Restoring => _state.Restoring;

    /// <summary>
    /// Gets a value indicating whether an uninstall runs or the server PC is clean already, so no wake, stop or sleep happens. <see cref="Restoring"/> is true too.
    /// </summary>
    public bool Uninstalling => _state.Uninstalling;

    /// <summary>
    /// Gets a value indicating whether the last wake was cut short by a manual stop.
    /// </summary>
    public bool StartStopped => _wake.StartStopped;

    /// <summary>
    /// Gets or sets a hook run when the PC is up that was woken for a start a manual stop ended, not when it was woken again.
    /// </summary>
    public Func<Task>? PcUnneeded
    {
        get => _wake.PcUnneeded;
        set => _wake.PcUnneeded = value;
    }

    /// <summary>
    /// Gets why the last stop failed, null = it worked.
    /// </summary>
    public string? StopError => _stop.StopError;

    /// <summary>
    /// Gets the short-lived cache of the server's real status JSON, used to answer server-list pings.
    /// </summary>
    public StatusCache Status { get; }

    /// <summary>
    /// Gets or sets the max-players value from the last read server properties, null = never read.
    /// </summary>
    public int? KnownMax { get; set; }

    /// <summary>
    /// Gets slots for pings and events: the server's own, motd.max_players only until it was read.
    /// </summary>
    public int MaxPlayers => KnownMax ?? Config.Motd.MaxPlayers;

    /// <summary>
    /// Gets the last seen real Minecraft version, null = never seen.
    /// </summary>
    public ServerVersion? Version => _version.Current;

    /// <summary>
    /// Gets the number of failed wakes in a row. It resets after a successful boot.
    /// </summary>
    public int Failures => _backoff.Failures;

    /// <summary>
    /// Gets the time until the next wake is allowed, zero = no cooldown or backoff running.
    /// </summary>
    public TimeSpan CooldownRemaining => _backoff.Remaining;

    /// <summary>
    /// Returns the end of the current forced-off window, or null when none is active and a wake is allowed.
    /// </summary>
    /// <returns>
    /// The local end time as HH:mm, or null when no off window is active.
    /// </returns>
    public string? ForcedOffUntil() => _offWindow.Until();

    /// <summary>
    /// Marks a control wake inside the off window, so that the window leaves this start alone.
    /// </summary>
    public void ForceStart() => _offWindow.ForceStart();

    /// <summary>
    /// Returns whether a ForceStart in the off window is running now.
    /// </summary>
    /// <returns>
    /// True when the server is not stopped by the off window until it ends; otherwise, false.
    /// </returns>
    public bool ForcedStartRunning() => _offWindow.ForcedStartRunning();

    /// <summary>
    /// Wakes the server, and parallel callers share one wake.
    /// </summary>
    /// <param name="by">The player who caused the wake, for the webhook; the first caller wins.</param>
    /// <param name="ct">The token that cancels only this caller's wait, not the wake.</param>
    /// <returns>
    /// A task with true when the server is online; otherwise, false when the wake failed, a restore runs or the state is still <see cref="ServerState.Starting"/> after mc_ready.
    /// </returns>
    public Task<bool> WakeAsync(string? by = null, CancellationToken ct = default) => _wake.WakeAsync(() => NoWorld, by, ct);

    /// <summary>
    /// Wakes only the PC, not Minecraft.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with true when the PC came up within the boot timeout; otherwise, false.
    /// </returns>
    public Task<bool> WakePcAsync(CancellationToken ct = default) => _wake.WakePcAsync(ct);

    /// <summary>
    /// Stops the container (Online -> Stopping -> Asleep). A manual stop ends the wait of a running start.
    /// </summary>
    /// <param name="cause">The reason for the stop; it picks the webhook event.</param>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with true when the server stopped or was not running; otherwise, false.
    /// </returns>
    public Task<bool> StopAsync(StopCause cause = StopCause.Manual, CancellationToken ct = default) => _stop.StopAsync(cause, ct);

    /// <summary>
    /// Asks whether the PC itself is asleep or off; the Asleep state only says Minecraft is stopped. Waits up to 3 s on the probe when it sleeps.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with true when the PC is asleep and no SSH connection is possible; otherwise, false.
    /// </returns>
    public Task<bool> PcAsleepAsync(CancellationToken ct = default) => _stop.PcAsleepAsync(ct);

    /// <summary>
    /// Moves to Online when the status ping answers and to Asleep when the container or PC is off. It is skipped while a wake or stop runs.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with the server state after the check.
    /// </returns>
    public Task<ServerState> RefreshAsync(CancellationToken ct = default) => _start.RefreshAsync(ct);

    /// <summary>
    /// Runs a restore or a world switch with every start locked out until it ends, whether it succeeds or fails.
    /// </summary>
    /// <param name="restore">The restore or switch operation to run.</param>
    /// <param name="ct">The token that cancels the wait for a running stop.</param>
    /// <returns>
    /// A task with the result of the restore operation.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the server runs or starts, or another restore runs.</exception>
    public Task<string> RestoreAsync(Func<Task<string>> restore, CancellationToken ct = default) => _lockout.RestoreAsync(restore, ct);

    /// <summary>
    /// Locks the server so that nothing wakes or stops it anymore.
    /// </summary>
    public void LockForUninstall() => _state.LockForUninstall();

    /// <summary>
    /// Cleans the server PC with everything else locked out, and the lock stays when the cleanup worked.
    /// </summary>
    /// <param name="run">The server PC operation that stops the server itself.</param>
    /// <returns>
    /// A task that completes when the operation has finished; the lock stays when it worked.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the server starts or a restore runs.</exception>
    public Task UninstallAsync(Func<Task> run) => _lockout.UninstallAsync(run);
}
