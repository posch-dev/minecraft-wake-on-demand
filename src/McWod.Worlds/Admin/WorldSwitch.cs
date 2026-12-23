using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Minecraft.Server;

namespace McWod.Worlds.Admin;

/// <summary>
/// Selects and creates worlds together with their settings, and keeps version and type per world.
/// </summary>
internal sealed partial class WorldSwitch
{
    private readonly GameplayState _state;
    private readonly Func<bool> _transferReady;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldSwitch"/> class. It works on the given state, and the callback tells whether a transfer host is set.
    /// </summary>
    /// <param name="state">The loaded state and its lock.</param>
    /// <param name="transferReady">A callback that tells whether a transfer host is set.</param>
    internal WorldSwitch(GameplayState state, Func<bool> transferReady)
    {
        _state = state;
        _transferReady = transferReady;
    }

    /// <summary>
    /// Matches a version word the wrapper takes.
    /// </summary>
    /// <returns>
    /// A regex that matches a version word the wrapper takes.
    /// </returns>
    [GeneratedRegex(@"^(LATEST|SNAPSHOT|\d{1,2}\.\d{1,2}(\.\d{1,2})?(-(pre|rc)\d{1,2}|-snapshot-\d{1,2})?|\d{2}w\d{2}[a-z])$", RegexOptions.CultureInvariant)]
    internal static partial Regex VersionWord();

    /// <summary>
    /// Matches a server type the wrapper takes.
    /// </summary>
    /// <returns>
    /// A regex that matches a server type the wrapper takes.
    /// </returns>
    [GeneratedRegex("^(VANILLA|PAPER|FABRIC|FORGE)$", RegexOptions.CultureInvariant)]
    internal static partial Regex TypeWord();

    /// <summary>
    /// Selects a world for the next start, and its settings and lists go with it.
    /// </summary>
    /// <param name="args">The world name.</param>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the wrapper's answer line.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the server runs, there is no such world or the wrapper failed.</exception>
    internal Task<string> SelectAsync(IReadOnlyList<string> args, string? version, CancellationToken ct)
    {
        AdminShell.Check("world-select", args);
        if (args is not [var world])
        {
            throw new BackendException("bad argument");
        }

        var values = _state.Values;
        return _state.LockedAsync(version, w => SwitchAsync(w, "world-select", [world], k => values.Effective(world, k), k => values.Own(world, k), ct), ct);
    }

    /// <summary>
    /// Renames a world with everything saved for it.
    /// </summary>
    /// <param name="world">The directory name of the world until now.</param>
    /// <param name="name">The new directory name.</param>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the wait, a rename that began goes to its end.</param>
    /// <returns>
    /// A task with the wrapper's answer line.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the server runs, the name is bad or taken, or the wrapper failed.</exception>
    internal Task<string> RenameAsync(string world, string name, string? version, CancellationToken ct)
    {
        AdminShell.CheckWorld(name);
        return _state.LockedAsync(
            version,
            w =>
            {
                GameplayState.CheckWorld(w, world);

                // no cancel here: the folder would have the new name and the settings the old one
                return _state.Shell.ChangeAsync("world-rename", [world, name], CancellationToken.None);
            },
            ct);
    }

    /// <summary>
    /// Creates and selects a world with the given settings.
    /// </summary>
    /// <param name="args">The world name, the seed if wanted, then setting=value words.</param>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the wrapper's answer line.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the server runs, the name is taken, a value is bad or the wrapper failed.</exception>
    internal Task<string> CreateAsync(IReadOnlyList<string> args, string? version, CancellationToken ct)
    {
        AdminShell.Check("world-create", args);
        var named = args.TakeWhile(a => !a.Contains('=', StringComparison.Ordinal)).ToArray();
        var given = new Dictionary<string, string>(StringComparer.Ordinal);
        if (named.Length > 2)
        {
            throw new BackendException("bad argument");
        }

        foreach (var word in args.Skip(named.Length))
        {
            var pair = word.Split('=', 2);
            if (pair.Length < 2 || !given.TryAdd(pair[0], pair[1]))
            {
                throw new BackendException("bad argument");
            }
        }

        return _state.LockedAsync(
            version,
            async w =>
            {
                var values = _state.Values;
                var (built, target) = CheckNew(w, given);
                var own = given.GetValueOrDefault(Gameplay.Hardcore, "false");
                var answer = await SwitchAsync(w, "world-create", named, k => given.GetValueOrDefault(k, Gameplay.Default(k)), k => built.GetValueOrDefault(k) ?? w.Props.GetValueOrDefault(k == WorldValues.Version ? "env.VERSION" : "env.TYPE"), ct).ConfigureAwait(false);
                values.Begin(named[0], own, w.Props);
                foreach (var (key, value) in built)
                {
                    values.SetOwn(named[0], key, value);
                }

                foreach (var (key, value) in given.Where(g => g.Key != Gameplay.Hardcore))
                {
                    var saved = Gameplay.SavedKey(key, target);
                    var raw = saved == key || target is null ? value : Gameplay.ToServer(key, value, target);
                    values.SetOwn(named[0], saved, raw == Gameplay.Default(saved) ? null : raw);
                }

                return answer;
            },
            ct);
    }

    /// <summary>
    /// Sets the version or type of a world. The played world changes now, and another world is only remembered.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <param name="key">The key, either <see cref="WorldValues.Version"/> or <see cref="WorldValues.Type"/>.</param>
    /// <param name="value">The new value, like 1.21.4 or FABRIC.</param>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with a text for the user that tells what happened.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the value is bad, there is no such world, the server is not compose or the wrapper failed.</exception>
    internal Task<string> SetBuildAsync(string world, string key, string value, string? version, CancellationToken ct)
    {
        var ok = key == WorldValues.Version ? VersionWord().IsMatch(value) : key == WorldValues.Type && TypeWord().IsMatch(value);
        AdminShell.CheckWorld(world);
        return !ok
            ? throw new BackendException($"bad {key}")
            : _state.LockedAsync(
                version,
                async w =>
                {
                    GameplayState.CheckWorld(w, world);
                    if (!w.Props.ContainsKey("env.VERSION"))
                    {
                        throw new BackendException("version and type need backend compose");
                    }

                    if (world == w.Current)
                    {
                        return await _state.Shell.ChangeAsync("set-" + key, [value], ct).ConfigureAwait(false);
                    }

                    _state.Values.SetOwn(world, key, value);
                    return _state.Shell.Pending.SaveError is { } error ? throw new BackendException($"{key} could not be saved: {error}") : $"{key} saved for {WorldName.Shown(world)}, set when it is selected";
                },
                ct);
    }

    /// <summary>
    /// Reads the version and type each world has, where the played world takes them from .env.
    /// </summary>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the version and type per world, which is empty without compose.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the wrapper failed.</exception>
    internal Task<Dictionary<string, (string Version, string Type)>> BuildsAsync(string? version, CancellationToken ct)
    {
        var values = _state.Values;
        return _state.LockedAsync(
            version,
            w => Task.FromResult((w.Worlds ?? [w.Current]).Where(_ => w.Props.ContainsKey("env.VERSION")).ToDictionary(n => n, n => (values.Own(n, WorldValues.Version) ?? w.Props["env.VERSION"], values.Own(n, WorldValues.Type) ?? w.Props.GetValueOrDefault("env.TYPE") ?? "PAPER"))),
            ct);
    }

    // property=value words, a property never seen on the server is left out
    private static IEnumerable<string> Settings(Version? version, Func<string, string?> get) =>
        GameplayState.Properties(version).Select(k => (Key: k, Value: get(k))).Where(p => p.Value is not null).Select(p => $"{p.Key}={p.Value}");

    // version and type of the world, compose only (only it has them in env)
    private static IEnumerable<string> Build(WorldContext w, Func<string, string?> get) =>
        w.Props.ContainsKey("env.VERSION") ? new[] { WorldValues.Version, WorldValues.Type }.Select(k => (Key: k, Value: get(k))).Where(p => p.Value is not null).Select(p => $"mc-{p.Key}={p.Value}") : [];

    // version and type, then each setting, as saving checks it but for the version the new world gets
    private (Dictionary<string, string> Built, Version? Target) CheckNew(WorldContext w, Dictionary<string, string> given)
    {
        var built = new Dictionary<string, string>();
        foreach (var (word, key, ok) in new[] { (NewWorld.BuildWord + WorldValues.Version, WorldValues.Version, VersionWord()), (NewWorld.BuildWord + WorldValues.Type, WorldValues.Type, TypeWord()) })
        {
            if (given.Remove(word, out var value))
            {
                built[key] = ok.IsMatch(value) ? value : throw new BackendException($"{key}: bad {key}");
            }
        }

        if (built.Count > 0 && !w.Props.ContainsKey("env.VERSION"))
        {
            throw new BackendException("version: version and type need backend compose");
        }

        var target = GameVersions.ParseVersion(built.GetValueOrDefault(WorldValues.Version) ?? w.Props.GetValueOrDefault("env.VERSION")) ?? w.Version;
        var name = built.GetValueOrDefault(WorldValues.Version) ?? w.Props.GetValueOrDefault("env.VERSION") ?? "this version";
        if (NewWorld.CheckSettings(given, target, name) is { } problem)
        {
            throw new BackendException(problem);
        }

        return given.GetValueOrDefault(Gameplay.AcceptsTransfers) == "true" && !_transferReady() ? throw new BackendException($"{Gameplay.AcceptsTransfers}: {GameplayState.TransferNeedsHost}") : (built, target);
    }

    private async Task<string> SwitchAsync(WorldContext w, string verb, string[] world, Func<string, string?> get, Func<string, string?> build, CancellationToken ct)
    {
        // the target world's version decides which keys exist, not the one that ran
        var version = GameVersions.ParseVersion(build(WorldValues.Version)) ?? w.Version;
        var answer = await _state.Shell.ApplyChangeAsync(verb, [.. world, .. Settings(version, get), .. Build(w, build)], ct).ConfigureAwait(false);
        PlayerLists.See(_state.Shell.Pending, world[0]);
        return answer;
    }
}
