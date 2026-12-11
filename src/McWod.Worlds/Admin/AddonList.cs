using System.Globalization;
using McWod.Core;
using McWod.Minecraft.Server;

namespace McWod.Worlds.Admin;

/// <summary>
/// Lists the plugins or mods a world has and finds the ones a switch to another game version or server type would break.
/// </summary>
internal sealed class AddonList
{
    private readonly ModrinthTarget _target;
    private readonly DatapackAdmin _datapacks;
    private readonly ModrinthNames _names;

    /// <summary>
    /// Initializes a new instance of the <see cref="AddonList"/> class. It needs the target for wrapper, client, version and type, the datapack admin that remembers where files came from, and the names lookup for project titles.
    /// </summary>
    /// <param name="target">The target that gives the wrapper, client, version and type.</param>
    /// <param name="datapacks">The datapack admin that remembers where files came from.</param>
    /// <param name="names">The lookup for project titles.</param>
    internal AddonList(ModrinthTarget target, DatapackAdmin datapacks, ModrinthNames names)
    {
        _target = target;
        _datapacks = datapacks;
        _names = names;
    }

    /// <summary>
    /// Lists the jars of a world, asking modrinth for their display titles once per call.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the jars of the world.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the world is bad or vanilla, or the wrapper failed.</exception>
    internal async Task<List<AddonInfo>> AddonsAsync(string world, string? version, CancellationToken ct)
    {
        var list = await JarsAsync(world, version, ct).ConfigureAwait(false);
        var unknown = list.Where(a => a.ModrinthSlug is not null && a.ModrinthName is null).ToList();
        if (unknown.Count == 0 || _names.Resting)
        {
            return list;
        }

        var names = await _names.NamesAsync(unknown.Select(a => a.ModrinthSlug!), ct).ConfigureAwait(false);
        foreach (var a in unknown.Where(a => names.ContainsKey(a.ModrinthSlug!)))
        {
            a.ModrinthName = names[a.ModrinthSlug!];
            _datapacks.RememberTitle(world, a.Name, a.ModrinthSlug!, a.ModrinthName);
        }

        return list;
    }

    /// <summary>
    /// Finds the jars that would stop working after a switch to a new game version, and optionally a new server type.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <param name="newVersion">The game version to switch to.</param>
    /// <param name="newType">The server type to switch to, or null to keep the current one.</param>
    /// <param name="version">The server version name, or null to read it from env.VERSION.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the jars that would break, which is empty when all fit.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the version is bad or modrinth failed.</exception>
    internal async Task<List<AddonInfo>> BreakingAsync(string world, string newVersion, string? newType, string? version, CancellationToken ct)
    {
        var m = _target.Client();
        var target = GameVersions.ParseVersion(newVersion);
        if (target is null && newVersion != "LATEST")
        {
            throw new BackendException("bad version");
        }

        var now = (await _target.BuildAsync(world, version, ct).ConfigureAwait(false)).Type.ToUpperInvariant();
        var type = (newType ?? now).ToUpperInvariant();
        if (!WorldSwitch.TypeWord().IsMatch(type))
        {
            throw new BackendException("bad server type");
        }

        if (now == "VANILLA")
        {
            return [];
        }

        var jars = await JarsAsync(world, version, ct).ConfigureAwait(false);
        if (type == "VANILLA" || ModrinthNaming.AddonKind(type).Loaders[0] != ModrinthNaming.AddonKind(now).Loaders[0])
        {
            return jars; // another loader or none: no jar of this world is loaded any more, from modrinth or not
        }

        // LATEST means the newest release of this type; no list, no warning
        if (target is null)
        {
            try
            {
                target = _target.Shell.Versions is { } list ? GameVersions.ParseVersion((await list.ListAsync(type, ct).ConfigureAwait(false)).ElementAtOrDefault(1)) : null;
            }
            catch (BackendException)
            {
            }

            if (target is null)
            {
                return [];
            }
        }

        var loaders = ModrinthNaming.AddonKind(type).Loaders;
        var broken = new List<AddonInfo>();
        foreach (var a in jars.Where(a => a.ModrinthSlug is not null))
        {
            if (await m.LatestAsync(a.ModrinthSlug!, ModrinthNaming.GameVersion(target), loaders, ct).ConfigureAwait(false) is null)
            {
                broken.Add(a);
            }
        }

        return broken;
    }

    private async Task<List<AddonInfo>> JarsAsync(string world, string? version, CancellationToken ct)
    {
        AdminShell.CheckWorld(world);
        var dir = ModrinthNaming.AddonKind((await _target.BuildAsync(world, version, ct).ConfigureAwait(false)).Type).Dir;
        var list = new List<AddonInfo>();
        foreach (var l in (await _target.Shell.RunAsync($"mp-list {world} {dir}", AdminShell.Short, ct).ConfigureAwait(false)).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = l.Split(' ');
            if (p[0] == "jar" && p.Length == 3 && long.TryParse(p[2], CultureInfo.InvariantCulture, out var kb))
            {
                var name = p[1].Replace("%20", " ", StringComparison.Ordinal);
                var from = _datapacks.Remembered(world, name);
                list.Add(new AddonInfo { Name = name, SizeBytes = kb * 1024, ModrinthSlug = from?.Slug, ModrinthVersion = from?.Number, ModrinthName = from?.Title });
            }
        }

        return list;
    }
}
