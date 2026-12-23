using McWod.Core;
using McWod.Minecraft.Server;

namespace McWod.Worlds.Admin;

/// <summary>
/// Reads and changes the settings that every world has its own values of, which are properties or gamerules depending on the server version.
/// </summary>
public sealed class GameplayAdmin
{
    private readonly GameplayState _state;
    private readonly GameplayWriter _writer;
    private readonly WorldSwitch _worlds;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameplayAdmin"/> class. It runs its calls through the given shared wrapper access.
    /// </summary>
    /// <param name="shell">The shared wrapper access that runs the calls.</param>
    internal GameplayAdmin(AdminShell shell)
    {
        _state = new GameplayState(shell);
        _writer = new GameplayWriter(_state, () => TransferReady(), () => TransferTurnedOn?.Invoke());
        _worlds = new WorldSwitch(_state, () => TransferReady());
    }

    /// <summary>
    /// Gets or sets a callback that tells whether a transfer host is set. Without one, transfer cannot be turned on.
    /// </summary>
    public Func<bool> TransferReady { get; set; } = static () => true;

    /// <summary>
    /// Gets or sets a callback that is called when transfer was turned on for the running world, which the server takes at its next start.
    /// </summary>
    public Action? TransferTurnedOn { get; set; }

    /// <summary>
    /// Gets or sets the function that returns the SHA-1 of the pack behind a link. Tests replace it.
    /// </summary>
    internal Func<string, CancellationToken, Task<string>> PackSha1 { get; set; } = PackSum.OfAsync;

    /// <summary>
    /// Gets the value of a world that waits for its next start, or null when none waits.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="key">The setting key, like pvp.</param>
    /// <returns>
    /// The waiting value, or null when nothing waits.
    /// </returns>
    public string? Saved(string world, string key) => _state.Values.Waits(world, key) ? _state.Values.Effective(world, key) : null;

    /// <summary>
    /// Sets one of the <see cref="Gameplay.WorldKeys"/> for a world as a property or a gamerule, depending on the server version.
    /// </summary>
    /// <param name="key">The setting key, like pvp.</param>
    /// <param name="value">The new value, like false.</param>
    /// <param name="version">The server version name, or null to read env.VERSION.</param>
    /// <param name="online">True when the server is online; otherwise, gamerules are saved for the next start.</param>
    /// <param name="world">The world directory name, or null for the selected world.</param>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// A task with a text that says what happened, for the user.
    /// </returns>
    /// <exception cref="BackendException">The value is bad, the setting is not in this version, or rcon or the wrapper failed.</exception>
    public async Task<string> SetAsync(string key, string value, string? version, bool online, string? world = null, CancellationToken ct = default)
    {
        GameplayWriter.Changeable(key);
        if (!Gameplay.IsValid(key, value))
        {
            throw new BackendException($"bad value for {key}");
        }

        // the sum is taken first: a pack that cannot be loaded changes nothing
        var sum = key == Gameplay.ResourcePack && value.Length > 0 ? await PackSha1(value, ct).ConfigureAwait(false) : null;
        return await _state.LockedAsync(version, w => _writer.ChangeWithSumAsync(w, key, value, sum, online, world, ct), ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the own value of a world for a setting, so that the game's default counts again.
    /// </summary>
    /// <param name="key">One of <see cref="Gameplay.WorldKeys"/>, the setting to reset.</param>
    /// <param name="world">The world directory name.</param>
    /// <param name="version">The server version name, or null to read env.VERSION.</param>
    /// <param name="online">True when the server is online.</param>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// A task with a text that says what happened, for the user.
    /// </returns>
    /// <exception cref="BackendException">The setting is not in this version, or rcon or the wrapper failed.</exception>
    public Task<string> ResetAsync(string key, string world, string? version, bool online, CancellationToken ct = default)
    {
        GameplayWriter.Changeable(key);
        AdminShell.CheckWorld(world);
        return _state.LockedAsync(version, w => _writer.ChangeWithSumAsync(w, key, null, null, online, world, ct), ct);
    }

    /// <summary>
    /// Reads the gameplay settings of a world as the running server has them, or the saved ones when it is not running.
    /// </summary>
    /// <param name="version">The server version name, or null to read env.VERSION.</param>
    /// <param name="online">True when the server is online; otherwise, there is no rcon.</param>
    /// <param name="world">The world to show, or null for the selected world; rcon is only used when it is the running one.</param>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// A task with the key-to-value map ("unavailable" when the version lacks the key, left out when unknown) and the gamerules that wait for the world to run.
    /// </returns>
    /// <exception cref="BackendException">The wrapper or rcon failed.</exception>
    public Task<(Dictionary<string, string> Values, string[] Pending)> ReadAsync(string? version, bool online, string? world = null, CancellationToken ct = default) => _state.LockedAsync(
        version,
        async w =>
        {
            GameplayState.CheckWorld(w, world ??= w.Current);
            if (w.Version is null)
            {
                throw new BackendException(AdminShell.VersionUnknown);
            }

            if (online && world == w.Current)
            {
                await _writer.SyncRulesAsync(w, ct).ConfigureAwait(false);
            }

            return GameplayView.Of(_state.Values, w, world);
        },
        ct);

    /// <summary>
    /// Reads the game's defaults and the own values each world has.
    /// </summary>
    /// <param name="version">The server version name, or null to read env.VERSION.</param>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// A task with the selected world, all worlds, the default per key, and per world its own keys and values.
    /// </returns>
    /// <exception cref="BackendException">The wrapper failed.</exception>
    public Task<(string Current, string[] Worlds, Dictionary<string, string> Defaults, Dictionary<string, Dictionary<string, string>> Own)> WorldsAsync(string? version, CancellationToken ct = default) => _state.LockedAsync(
        version,
        w =>
        {
            var worlds = w.Worlds is { Length: > 0 } all ? all : [w.Current];
            return Task.FromResult((w.Current, worlds, GameplayView.Shown(w, Gameplay.Default), worlds.ToDictionary(n => n, n => GameplayView.Shown(w, k => _state.Values.Own(n, k)))));
        },
        ct);

    /// <summary>
    /// Selects a world for the next start. Its settings and lists go with it in one wrapper call, all or nothing.
    /// </summary>
    /// <param name="args">The arguments, holding the world name.</param>
    /// <param name="version">The server version name, or null to read env.VERSION.</param>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// A task with the wrapper's answer line.
    /// </returns>
    /// <exception cref="BackendException">The server runs, there is no such world, or the wrapper failed.</exception>
    public Task<string> SelectAsync(IReadOnlyList<string> args, string? version, CancellationToken ct = default) => _worlds.SelectAsync(args, version, ct);

    /// <summary>
    /// Renames a world, its settings, look and symbol keep belonging to it.
    /// </summary>
    /// <param name="world">The directory name of the world until now.</param>
    /// <param name="name">The new directory name.</param>
    /// <param name="version">The server version name, or null to read env.VERSION.</param>
    /// <param name="ct">The token that cancels the wait, a rename that began goes to its end.</param>
    /// <returns>
    /// A task with the wrapper's answer line.
    /// </returns>
    /// <exception cref="BackendException">The server runs, the name is bad or taken, or the wrapper failed.</exception>
    public Task<string> RenameAsync(string world, string name, string? version, CancellationToken ct = default) => _worlds.RenameAsync(world, name, version, ct);

    /// <summary>
    /// Creates and selects a world. It starts with the game's defaults plus its hardcore flag and the given settings, checked for the version it gets.
    /// </summary>
    /// <param name="args">The world name, the seed if wanted, then setting=value words of <see cref="Gameplay.WorldKeys"/>, mc-version= and mc-type=.</param>
    /// <param name="version">The server version name, or null to read env.VERSION.</param>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// A task with the wrapper's answer line.
    /// </returns>
    /// <exception cref="BackendException">The server runs, the name is taken, a value is bad (the message starts with its field), or the wrapper failed.</exception>
    public Task<string> CreateAsync(IReadOnlyList<string> args, string? version, CancellationToken ct = default) => _worlds.CreateAsync(args, version, ct);

    /// <summary>
    /// Sets the version or type of a world. The played world changes like set-version or set-type, and another world is only remembered for its next start.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="key">The key to set, either <see cref="WorldValues.Version"/> or <see cref="WorldValues.Type"/>.</param>
    /// <param name="value">The new value, like 1.21.4 or FABRIC.</param>
    /// <param name="version">The server version name, or null to read env.VERSION.</param>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// A task with a text that says what happened, for the user.
    /// </returns>
    /// <exception cref="BackendException">The value is bad, there is no such world, the server is not run through compose, or the wrapper failed.</exception>
    public Task<string> SetBuildAsync(string world, string key, string value, string? version, CancellationToken ct = default) => _worlds.SetBuildAsync(world, key, value, version, ct);

    /// <summary>
    /// Reads the version and server type each world has, where the played world takes them from the .env file.
    /// </summary>
    /// <param name="version">The server version name, or null to read env.VERSION.</param>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// A task with the (version, type) of each world, empty without compose.
    /// </returns>
    /// <exception cref="BackendException">The wrapper failed.</exception>
    public Task<Dictionary<string, (string Version, string Type)>> BuildsAsync(string? version, CancellationToken ct = default) => _worlds.BuildsAsync(version, ct);

    /// <summary>
    /// Tells whether players of this world are sent on to the server, which needs the server to be on and the version to support transfers.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="version">The running server version name.</param>
    /// <returns>
    /// True when players of this world are sent on to the server; otherwise, false, and they go through the proxy.
    /// </returns>
    public bool Transfers(string world, string? version) => Gameplay.Resolve(Gameplay.AcceptsTransfers, GameVersions.ParseVersion(version)) is not null && _state.Values.Own(world, Gameplay.AcceptsTransfers) == "true";

    /// <summary>
    /// Takes over what was changed in the game and sets what waits for the running world. Call it when the server came online.
    /// </summary>
    /// <param name="version">The server version name, or null to read env.VERSION.</param>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// A task that completes when all pending settings are set.
    /// </returns>
    /// <exception cref="BackendException">Rcon is not up yet; the rest stays saved.</exception>
    internal Task ApplyPendingAsync(string? version, CancellationToken ct) => _state.LockedAsync(
        version,
        async w =>
        {
            await _writer.SyncRulesAsync(w, ct).ConfigureAwait(false);

            // Paper takes the property only for a new world
            if (w.Props.GetValueOrDefault("difficulty") is "peaceful" or "easy" or "normal" or "hard")
            {
                await _state.Shell.Backend.RconAsync("difficulty " + w.Props["difficulty"], ct).ConfigureAwait(false);
            }

            return true;
        },
        ct);

    /// <summary>
    /// Sets the PROXY protocol switch for the world that starts: on for Paper behind the proxy, off for transfer, Vanilla and Fabric.
    /// </summary>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// A task with true when the server will expect PROXY headers; otherwise, false.
    /// </returns>
    /// <exception cref="BackendException">The wrapper failed.</exception>
    internal Task<bool> ProxyProtocolAsync(CancellationToken ct) => _state.LockedAsync(
        null,
        async w =>
        {
            var transfers = Gameplay.Resolve(Gameplay.AcceptsTransfers, w.Version) is not null && _state.Values.Own(w.Current, Gameplay.AcceptsTransfers) == "true";
            var type = _state.Values.Own(w.Current, WorldValues.Type) ?? w.Props.GetValueOrDefault("env.TYPE") ?? "PAPER";

            // paper-global.yml and the header exist from Paper 1.19; unknown version (LATEST) counts as new
            var want = !transfers && type.Equals("PAPER", StringComparison.OrdinalIgnoreCase) && (w.Version is null || w.Version >= new Version(1, 19));
            var answer = await _state.Shell.ApplyChangeAsync("proxy-protocol", [want ? "on" : "off"], ct).ConfigureAwait(false);
            return answer.StartsWith("proxy-protocol on", StringComparison.Ordinal);
        },
        ct);
}
