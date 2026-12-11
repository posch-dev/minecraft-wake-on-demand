using System.Diagnostics.CodeAnalysis;
using McWod.Core;

namespace McWod.Worlds.Admin;

/// <summary>
/// Loads the server's state for gameplay work, one caller at a time, and converts old saved forms to the current ones.
/// </summary>
[SuppressMessage("Reliability", "CA1001", Justification = "SemaphoreSlim w/o wait handle, nothing to dispose")]
internal sealed class GameplayState
{
    /// <summary>
    /// Gets the refusal text shown when transfer is turned on without a host.
    /// </summary>
    internal const string TransferNeedsHost = "transfer needs a public host, set it on the McWOD page first";

    // what was read and what is saved have to fit, else our own change looks like one by hand
    private readonly SemaphoreSlim _one = new(1, 1);

    /// <summary>
    /// Initializes a new instance of the <see cref="GameplayState"/> class. It loads the server's state through the given shared wrapper access.
    /// </summary>
    /// <param name="shell">The shared wrapper access.</param>
    internal GameplayState(AdminShell shell)
    {
        Shell = shell;
        Values = new WorldValues(shell.Pending);
    }

    /// <summary>
    /// Gets the shared wrapper access that reads and writes the server's settings.
    /// </summary>
    internal AdminShell Shell { get; }

    /// <summary>
    /// Gets the saved, own and seen values per world.
    /// </summary>
    internal WorldValues Values { get; }

    /// <summary>
    /// Lists the properties, not the gamerules, that a game version has.
    /// </summary>
    /// <param name="v">The server version, or null when it is unknown.</param>
    /// <returns>
    /// The keys of <see cref="Gameplay.WorldKeys"/> that are properties.
    /// </returns>
    internal static IEnumerable<string> Properties(Version? v) => Gameplay.WorldKeys.Where(k => Gameplay.Resolve(k, v) is { IsRule: false });

    /// <summary>
    /// Throws when a world name is bad or the server does not have that world.
    /// </summary>
    /// <param name="w">The loaded state of the server.</param>
    /// <param name="world">The world directory name.</param>
    /// <exception cref="BackendException">The world name is bad or the server does not have that world.</exception>
    internal static void CheckWorld(WorldContext w, string world)
    {
        AdminShell.CheckWorld(world);
        if (w.Worlds?.Contains(world) == false)
        {
            throw new BackendException($"no world {WorldName.Shown(world)}");
        }
    }

    /// <summary>
    /// Runs work on freshly loaded state, never two at once, and returns its result.
    /// </summary>
    /// <typeparam name="T">The type of the result of the work.</typeparam>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="work">The work to run with the loaded state.</param>
    /// <param name="ct">The token that cancels the wait and the work.</param>
    /// <returns>
    /// The result that the work returned.
    /// </returns>
    /// <exception cref="BackendException">The wrapper failed to load the state.</exception>
    internal async Task<T> LockedAsync<T>(string? version, Func<WorldContext, Task<T>> work, CancellationToken ct)
    {
        await _one.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await work(await LoadAsync(version, ct).ConfigureAwait(false)).ConfigureAwait(false);
        }
        finally
        {
            _one.Release();
        }
    }

    // reads the server and takes over what server.properties has by hand
    private async Task<WorldContext> LoadAsync(string? version, CancellationToken ct)
    {
        var props = await Shell.PropsAsync(ct).ConfigureAwait(false);
        var w = new WorldContext(props, AdminShell.FindVersion(version, props), AdminShell.CurrentWorld(props), props.GetValueOrDefault("worlds")?.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        MigrateLegacy(w);
        Values.DropMaster(w.Worlds ?? [w.Current]);
        foreach (var world in w.Worlds ?? [w.Current])
        {
            if (!Values.Known(world))
            {
                Values.Meet(world, props, Properties(w.Version));
            }
        }

        AdoptTransfer(w.Worlds ?? [w.Current]);
        Values.TakeBuild(w.Current, props);
        foreach (var key in Properties(w.Version))
        {
            // an empty pack is not listed, so it is only told from an unread file by the others
            var value = props.GetValueOrDefault(key) ?? (key is Gameplay.ResourcePack or Gameplay.PackSha1 && props.ContainsKey("max-players") ? string.Empty : null);
            if (value is not null)
            {
                Values.TakeProperty(w, key, value);
            }
        }

        return w;
    }

    // the old config had one switch for all worlds: each takes it once
    private void AdoptTransfer(IEnumerable<string> worlds)
    {
        if (Shell.Pending.All.GetValueOrDefault(Gameplay.TransferLegacy) is not { } old)
        {
            return;
        }

        foreach (var world in worlds.Where(_ => old == "true"))
        {
            Values.SetOwn(world, Gameplay.AcceptsTransfers, Values.Own(world, Gameplay.AcceptsTransfers) ?? "true");
        }

        Shell.Pending.Set(Gameplay.TransferLegacy, null);
    }

    // older gameplay.json: rule:world/key, before that bare keys for the selected world; both were set by the user for that world
    private void MigrateLegacy(WorldContext w)
    {
        const string Old = "rule:";
        foreach (var (full, value) in Shell.Pending.All.Where(kv => kv.Key.StartsWith(Old, StringComparison.Ordinal) || !kv.Key.Contains(':', StringComparison.Ordinal)))
        {
            var path = full.Contains(':', StringComparison.Ordinal) ? full[Old.Length..].Split('/', 2) : [w.Current, full];
            if (path.Length == 2 && Gameplay.Keys.Contains(path[1]))
            {
                var saved = Gameplay.SavedKey(path[1], w.Version);
                Values.SetOwn(path[0], saved, saved == path[1] ? value : Gameplay.ToServer(path[1], value, w.Version!));
            }

            Shell.Pending.Set(full, null);
        }
    }
}
