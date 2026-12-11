using McWod.Core;
using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Handles datapacks from modrinth: adding, updating and looking for updates. Download and hash check stay in the wrapper.
/// </summary>
internal sealed class ModrinthDatapacks
{
    private readonly ModrinthTarget _target;
    private readonly DatapackAdmin _datapacks;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModrinthDatapacks"/> class. It needs the target for client, version and type, the datapack admin that remembers where packs came from, and the names lookup for titles.
    /// </summary>
    /// <param name="target">The Modrinth target that provides the wrapper shell, the client and the game version.</param>
    /// <param name="datapacks">The datapack admin that lists, removes and remembers the packs.</param>
    internal ModrinthDatapacks(ModrinthTarget target, DatapackAdmin datapacks)
    {
        _target = target;
        _datapacks = datapacks;
    }

    /// <summary>
    /// Adds the newest fitting version of a pack and remembers its slug and version.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="slug">The Modrinth project slug of the datapack.</param>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the answer of the wrapper, followed by the slug and version number.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the slug is bad, no version fits this server, or the download or hash check failed.</exception>
    internal async Task<string> AddAsync(string world, string slug, string? version, CancellationToken ct)
    {
        var m = _target.Client();
        AdminShell.CheckWorld(world);
        ModrinthNaming.CheckSlug(slug);
        var gv = await _target.GameVersionAsync(version, ct).ConfigureAwait(false);
        var f = await LatestAsync(m, slug, gv, ct).ConfigureAwait(false);
        var name = ModrinthNaming.PackFileName(f);
        var reply = await _target.Shell.ChangeAsync("datapack-modrinth", [world, DatapackAdmin.Wire(name), f.Url, f.Sha512], ct).ConfigureAwait(false);
        _datapacks.Remember(world, name, f);
        return $"{reply} ({slug} {f.VersionNumber})";
    }

    /// <summary>
    /// Swaps a pack for its newest version and keeps its on or off state.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The file name of the pack inside the datapacks folder.</param>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with a message for the user that tells what happened.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the pack did not come from Modrinth, the server is running, no version fits, or the download failed.</exception>
    internal async Task<string> UpdateAsync(string world, string name, string? version, CancellationToken ct)
    {
        var m = _target.Client();
        AdminShell.CheckWorld(world);
        DatapackAdmin.CheckPack(name);
        var old = _datapacks.Remembered(world, name) ?? throw new BackendException($"{name} did not come from modrinth");
        var gv = await _target.GameVersionAsync(version, ct).ConfigureAwait(false);
        var f = await LatestAsync(m, old.Slug, gv, ct).ConfigureAwait(false);
        if (f.VersionId == old.VersionId)
        {
            return $"{name} is up to date ({old.Number})";
        }

        // add then remove would leave both packs if the server runs, so check first
        if ((await _target.Shell.RunAsync("status", AdminShell.Short, ct).ConfigureAwait(false)).Trim() != "stopped")
        {
            throw new BackendException("stop the server first");
        }

        var fresh = ModrinthNaming.PackFileName(f);
        var wasOff = (await _datapacks.ListAsync(world, false, ct).ConfigureAwait(false)).FirstOrDefault(p => p.Name == name)?.Enabled == false;
        if (fresh == name)
        {
            await _datapacks.RemoveAsync(world, name, ct).ConfigureAwait(false);
        }

        await _target.Shell.ChangeAsync("datapack-modrinth", [world, DatapackAdmin.Wire(fresh), f.Url, f.Sha512], ct).ConfigureAwait(false);
        if (fresh != name)
        {
            await _datapacks.RemoveAsync(world, name, ct).ConfigureAwait(false);
        }

        _datapacks.Remember(world, fresh, f);
        if (wasOff)
        {
            _target.Shell.Pending.Set(DatapackAdmin.PendingKey(world, fresh), "disable");
        }

        return $"{name} updated to {f.VersionNumber} ({fresh}), active after the next start";
    }

    /// <summary>
    /// Checks every modrinth pack of a world for a newer version.
    /// </summary>
    /// <param name="world">The world directory name, or null to use the selected world.</param>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with one entry per Modrinth pack that still exists; Latest stays empty when Modrinth knew nothing.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the world is bad, the version is unknown, or the wrapper failed.</exception>
    internal async Task<List<DatapackUpdate>> UpdatesAsync(string? world, string? version, CancellationToken ct)
    {
        var m = _target.Client();
        var current = await _target.Shell.CurrentWorldAsync(ct).ConfigureAwait(false);
        world ??= current;
        AdminShell.CheckWorld(world);
        var gv = await _target.GameVersionAsync(version, ct).ConfigureAwait(false);
        var list = new List<DatapackUpdate>();
        foreach (var p in (await _datapacks.ListAsync(world, false, ct).ConfigureAwait(false)).Where(p => p.ModrinthSlug is not null))
        {
            var u = new DatapackUpdate { Name = p.Name, Slug = p.ModrinthSlug!, Current = p.ModrinthVersion ?? string.Empty };
            try
            {
                if (await m.LatestAsync(p.ModrinthSlug!, gv, ct: ct).ConfigureAwait(false) is { } f)
                {
                    u.Latest = f.VersionNumber;
                    u.Available = f.VersionId != _datapacks.Remembered(world, p.Name)!.Value.VersionId;
                }
            }
            catch (BackendException)
            {
                // one failing lookup doesn't hide the others
            }

            list.Add(u);
        }

        return list;
    }

    private static async Task<ModrinthFile> LatestAsync(ModrinthClient m, string slug, string gv, CancellationToken ct) =>
        await m.LatestAsync(slug, gv, ct: ct).ConfigureAwait(false) ?? throw new BackendException($"no datapack version of {slug} for {gv}");
}
