using McWod.Core;
using McWod.Core.Events;
using McWod.Minecraft.Server;
using McWod.Remote.Backend;
using McWod.Remote.Ssh;
using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Administers the server over the wrapper. It hands out the parts for backups, packs and lists, and itself handles properties, worlds, stats, the console and the disk state.
/// </summary>
public sealed class ServerAdmin
{
    private readonly AdminShell _shell;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerAdmin"/> class. It needs the ssh runner, the rcon backend, the saved state and a clock, plus optional version lists that tell which Java a version needs.
    /// </summary>
    /// <param name="ssh">The ssh runner, which is a fake in tests.</param>
    /// <param name="backend">The rcon backend for tps, mspt and gamerules.</param>
    /// <param name="pending">The store for gamerules waiting for the next start, or null to keep them in memory only.</param>
    /// <param name="modrinth">The client for datapacks from modrinth, or null to make those commands fail.</param>
    /// <param name="time">The clock for the backup poll, which is a fake in tests, or null for the system clock.</param>
    /// <param name="versions">The lists that tell which Java a set version needs, or null to let the wrapper's table decide.</param>
    public ServerAdmin(ISshRunner ssh, IServerBackend backend, PendingGameplay? pending = null, ModrinthClient? modrinth = null, TimeProvider? time = null, GameVersions? versions = null)
    {
        _shell = new AdminShell(ssh, backend, pending ?? new PendingGameplay(null), time ?? TimeProvider.System, versions);
        _shell.Notable += (_, e) => Notable?.Invoke(this, e);
        _shell.Changed += verb => Changed?.Invoke(verb);
        Backups = new BackupAdmin(_shell);
        Background = new BackgroundChanges(_shell);
        Datapacks = new DatapackAdmin(_shell);
        Lists = new PlayerListAdmin(_shell);
        Players = new PlayerDetailAdmin(_shell);
        Gameplay = new GameplayAdmin(_shell);
        Modrinth = new ModrinthAdmin(_shell, Datapacks, modrinth, Gameplay);
        Items = new WorldItems(_shell.Pending);
    }

    /// <summary>
    /// Occurs when backup_failed, backup_done, disk_low, change_done or change_failed happens, for the webhooks. A backup_started event goes to the log only.
    /// </summary>
    public event EventHandler<WebhookEvent>? Notable;

    /// <summary>
    /// Occurs after a change command went through, and carries the verb of that command.
    /// </summary>
    public event Action<string>? Changed;

    /// <summary>
    /// Gets the wrapper commands that change something. They are run through <see cref="ChangeAsync"/>.
    /// </summary>
    public static IReadOnlySet<string> Changes => AdminShell.ChangeVerbs;

    /// <summary>
    /// Gets the part that handles automatic backups: settings, list, running one now and download.
    /// </summary>
    public BackupAdmin Backups { get; }

    /// <summary>
    /// Gets the part that runs risky changes on their own in the background.
    /// </summary>
    public BackgroundChanges Background { get; }

    /// <summary>
    /// Gets the part that lists, switches, adds and removes datapacks of a world.
    /// </summary>
    public DatapackAdmin Datapacks { get; }

    /// <summary>
    /// Gets the part that searches modrinth and installs datapacks, plugins and mods from it.
    /// </summary>
    public ModrinthAdmin Modrinth { get; }

    /// <summary>
    /// Gets the part that keeps whitelist, ops and bans of the whole server.
    /// </summary>
    public PlayerListAdmin Lists { get; }

    /// <summary>
    /// Gets the part that reads the locator bar colour and the ban reason per player.
    /// </summary>
    public PlayerDetailAdmin Players { get; }

    /// <summary>
    /// Gets the part that reads and changes gameplay settings and gamerules per world.
    /// </summary>
    public GameplayAdmin Gameplay { get; }

    /// <summary>
    /// Gets the part that stores the symbol shown for each world.
    /// </summary>
    public WorldItems Items { get; }

    /// <summary>
    /// Gets or sets the sync that renews the wrapper before each start. Null means it is never renewed.
    /// </summary>
    public WrapperSync? Wrapper { get; set; }

    /// <summary>
    /// Gets which disk is low and how much is free, or null when all is fine. The disk monitor sets it.
    /// </summary>
    public string? DiskProblem { get; internal set; }

    /// <summary>
    /// Gets a value indicating whether the last read of the worlds found one, where a new world that was never started counts. Null means the worlds were never read.
    /// </summary>
    public bool? HasWorld => _shell.HasWorld;

    /// <summary>
    /// Gets or sets a callback for a warning that does not stop the start. Null means warnings are dropped.
    /// </summary>
    public Action<string>? Warn { get; set; }

    /// <summary>
    /// Gets a value indicating whether the server was started with the PROXY protocol on, so that McWOD sends the header to it. The value is saved and survives a McWOD restart.
    /// </summary>
    public bool ProxyProtocol => _shell.Pending.All.GetValueOrDefault(global::McWod.Worlds.Admin.Gameplay.ProxyProtocolKey) == "true";

    /// <summary>
    /// Records that the wrapper refused a start because the server has no world.
    /// </summary>
    public void MarkNoWorld() => _shell.HasWorld = false;

    /// <summary>
    /// Runs a change command such as a world selection or a property change, and returns the wrapper's answer line.
    /// </summary>
    /// <param name="verb">The change command, one of <see cref="Changes"/>.</param>
    /// <param name="args">The words of the command, one each, where only the props-set value may contain spaces.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the wrapper's answer line.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the args are bad or the wrapper refused or failed, with the message from the wrapper.</exception>
    public Task<string> ChangeAsync(string verb, IReadOnlyList<string> args, CancellationToken ct = default) => _shell.ChangeAsync(verb, args, ct);

    /// <summary>
    /// Renews the wrapper when it is older, which never makes the call fail, and then writes whitelist, ops and bans saved while asleep into the server's files. Call it right before the start.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when the server may start.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the files were not written, so the server must not start.</exception>
    public async Task BeforeStartAsync(CancellationToken ct = default)
    {
        if (Wrapper is { } w)
        {
            await w.RunAsync(ct).ConfigureAwait(false);
        }

        await Lists.BeforeStartAsync(ct).ConfigureAwait(false);
        var on = false;
        try
        {
            on = await Gameplay.ProxyProtocolAsync(ct).ConfigureAwait(false);
        }
        catch (BackendException e) when (e.Message == AdminShell.WrapperOld)
        {
            // old wrapper that could not be renewed: start without the header, and McWOD sends none
            Warn?.Invoke("wrapper does not know proxy-protocol, starting without the PROXY header (Paper behind the proxy will see the proxy's address)");
        }

        _shell.Pending.Set(global::McWod.Worlds.Admin.Gameplay.ProxyProtocolKey, on ? "true" : null);
    }

    /// <summary>
    /// Sets what was saved while the server slept: gamerules, list changes and pack on or off. Call it when the server came online.
    /// </summary>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when all are set.
    /// </returns>
    /// <exception cref="BackendException">Thrown when rcon is not up yet; the rest stays saved.</exception>
    public async Task ApplyPendingAsync(string? version, CancellationToken ct = default)
    {
        try
        {
            await Gameplay.ApplyPendingAsync(version, ct).ConfigureAwait(false);
        }
        finally
        {
            // a refused gamerule must not keep a ban away
            await Lists.ApplyPendingAsync(ct).ConfigureAwait(false);
        }

        await Datapacks.ApplyPendingAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends one rcon command and returns the reply, for the console tab.
    /// </summary>
    /// <param name="command">The single-line rcon command.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the reply of the server.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the command failed.</exception>
    public Task<string> RconAsync(string command, CancellationToken ct = default) => _shell.Backend.RconAsync(command, ct);

    /// <summary>
    /// Reads cpu, memory and disk values, and also tps and mspt when the server is online and knows them.
    /// </summary>
    /// <param name="online">True when the server is online; otherwise, rcon is not used.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the stats, where unknown parts are null.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the wrapper failed.</exception>
    public async Task<ServerStats> StatsAsync(bool online, CancellationToken ct = default)
    {
        var s = ServerStats.Parse(await _shell.RunAsync("stats", AdminShell.Short, ct).ConfigureAwait(false));
        if (online)
        {
            s.Tps = await TpsAsync(ct).ConfigureAwait(false);
            s.Mspt = await RconNumberAsync("mspt", ct).ConfigureAwait(false);
        }

        return s;
    }

    /// <summary>
    /// Reads the known server.properties keys with \uXXXX escapes decoded. Keys that start with env. are compose settings.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the value by key.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the wrapper failed.</exception>
    public Task<Dictionary<string, string>> PropsAsync(CancellationToken ct = default) => _shell.PropsAsync(ct);

    /// <summary>
    /// Reads the world folders on the server PC and gives each its symbol. It also records whether the server has a world.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the world list.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the wrapper failed.</exception>
    public async Task<WorldList> WorldsAsync(CancellationToken ct = default)
    {
        var list = WorldList.Parse(await _shell.RunAsync("worlds", AdminShell.Short, ct).ConfigureAwait(false));
        Items.Assign(list.Worlds);
        _shell.HasWorld = list.HasWorld;
        return list;
    }

    /// <summary>
    /// Gives a world another symbol and returns the wrapper's answer.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <param name="item">The item id of the symbol.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the wrapper's answer line.
    /// </returns>
    /// <exception cref="BackendException">Thrown when there is no such world or item, another world has it, or the wrapper failed.</exception>
    public async Task<string> ChooseItemAsync(string world, string item, CancellationToken ct = default) =>
        (await WorldsAsync(ct).ConfigureAwait(false)).Worlds.Any(w => w.Name == world) ? Items.Choose(world, item) : throw new BackendException($"no world called {WorldName.Shown(world)}");

    /// <summary>
    /// Follows the server console, first the last 200 lines and then live, until the token is cancelled.
    /// </summary>
    /// <param name="line">The callback that receives each console line.</param>
    /// <param name="ct">The token that stops the console follow when it is cancelled.</param>
    /// <returns>
    /// A task that completes when the token is cancelled or the tail ended.
    /// </returns>
    /// <exception cref="BackendException">Thrown when ssh or the wrapper failed.</exception>
    public async Task ConsoleAsync(Action<string> line, CancellationToken ct = default)
    {
        var r = await AdminShell.SshAsync(() => _shell.Ssh.StreamAsync("logs", line, ct)).ConfigureAwait(false);
        if (r.ExitCode != 0 && !ct.IsCancellationRequested)
        {
            throw new BackendException(AdminShell.Clean(r.Output));
        }
    }

    /// <inheritdoc cref="AdminShell.UninstallPlanAsync"/>
    public Task<string> UninstallPlanAsync(CancellationToken ct) => _shell.UninstallPlanAsync(ct);

    /// <inheritdoc cref="AdminShell.UninstallAsync"/>
    public Task UninstallAsync(Action<string> line) => _shell.UninstallAsync(line);

    /// <summary>
    /// Tests whether the key login works. The answer itself does not matter, because docker may be gone already.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when the key login works.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the key login does not work.</exception>
    public Task UninstallLoginAsync(CancellationToken ct) => AdminShell.SshAsync(() => _shell.Ssh.RunAsync("status", AdminShell.Short, ct));

    /// <summary>
    /// Reads the ticks per second over rcon only, and returns null when the server does not know them.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the ticks per second, or null when the server does not know the command or does not answer.
    /// </returns>
    public Task<double?> TpsAsync(CancellationToken ct) => RconNumberAsync("tps", ct);

    /// <summary>
    /// Sets the disk problem. A disk_low event goes to the webhooks once when it shows up, and not again while the disk stays low.
    /// </summary>
    /// <param name="problem">The disk problem text, or null when the disk is fine again.</param>
    /// <param name="now">The time at which the problem was set.</param>
    public void SetDiskProblem(string? problem, DateTimeOffset now)
    {
        if (problem is not null && DiskProblem is null)
        {
            _shell.Notify(new WebhookEvent { Name = "disk_low", Time = now, Reason = problem });
        }

        DiskProblem = problem;
    }

    // paper and co know tps/mspt, vanilla answers "unknown command" = null
    private async Task<double?> RconNumberAsync(string cmd, CancellationToken ct)
    {
        try
        {
            return ServerStats.ParseTick(await _shell.Backend.RconAsync(cmd, ct).ConfigureAwait(false));
        }
        catch (BackendException)
        {
            return null;
        }
    }
}
