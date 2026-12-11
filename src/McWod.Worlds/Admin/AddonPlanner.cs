using McWod.Core;
using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Works out what installing a plugin or mod puts into a world: the project and the projects it requires, each in its newest fitting version. Nothing is installed by planning.
/// </summary>
internal sealed class AddonPlanner
{
    private const int MaxDepth = 5;
    private readonly ModrinthTarget _target;
    private readonly DatapackAdmin _datapacks;
    private readonly ModrinthNames _names;

    /// <summary>
    /// Initializes a new instance of the <see cref="AddonPlanner"/> class. It needs the target for client, version and type, the datapack admin that remembers where files came from, and the names lookup for project titles.
    /// </summary>
    /// <param name="target">The target that gives the client, the version and the type.</param>
    /// <param name="datapacks">The datapack admin that remembers where files came from.</param>
    /// <param name="names">The lookup for project titles.</param>
    internal AddonPlanner(ModrinthTarget target, DatapackAdmin datapacks, ModrinthNames names)
    {
        _target = target;
        _datapacks = datapacks;
        _names = names;
    }

    /// <summary>
    /// Plans an install and returns the world folder and the files to download, with the required projects first and the project itself last.
    /// </summary>
    /// <param name="world">The name of the world folder.</param>
    /// <param name="slug">The Modrinth slug of the project.</param>
    /// <param name="version">The server version name, or null to take env.VERSION.</param>
    /// <param name="ct">The token that cancels the planning.</param>
    /// <returns>
    /// A task with the addon folder and the files to download in install order.
    /// </returns>
    /// <exception cref="BackendException">The slug is bad, the project is already there, no version fits this world, or a name is taken by another file.</exception>
    internal async Task<(string Dir, List<ModrinthFile> Todo)> PlanAsync(string world, string slug, string? version, CancellationToken ct)
    {
        var m = _target.Client();
        AdminShell.CheckWorld(world);
        ModrinthNaming.CheckSlug(slug);
        var (gv, type) = await _target.BuildAsync(world, version, ct).ConfigureAwait(false);
        var (dir, loaders) = ModrinthNaming.AddonKind(type);
        var todo = new List<ModrinthFile>();
        var jars = (await _target.Shell.RunAsync($"mp-list {world} {dir} sha512", AdminShell.Long, ct).ConfigureAwait(false)).Split('\n').Select(l => l.Split(' '))
            .Where(p => p is ["jar", _, _, _]).Select(p => (Name: p[1].Replace("%20", " ", StringComparison.Ordinal), Sha: p[3])).ToList();

        // slugs, project ids and hashes of the jars in the folder
        var have = jars.Select(j => j.Sha).Concat(jars.Select(j => _datapacks.Remembered(world, j.Name)?.Slug).OfType<string>()).ToHashSet(StringComparer.Ordinal);
        if (jars.Count > 0)
        {
            have.UnionWith(await m.ProjectsAsync(jars.Select(j => j.Sha), ct).ConfigureAwait(false));
        }

        await ResolveAsync(m, slug, gv, loaders, dir, todo, have, 0, ct).ConfigureAwait(false);
        var names = await _names.NamesAsync(todo.Select(f => f.ProjectId), ct).ConfigureAwait(false);
        foreach (var f in todo.Where(f => names.ContainsKey(f.ProjectId)))
        {
            f.Title = names[f.ProjectId];
        }

        return todo.Select(ModrinthNaming.JarFileName).FirstOrDefault(n => jars.Exists(j => j.Name == n)) is { } taken
            ? throw new BackendException($"{taken} exists in {dir} but is another file")
            : (dir, todo);
    }

    // dependencies go before what needs them, one already there is kept in any version: two of a mod break the start
    private static async Task ResolveAsync(ModrinthClient m, string slug, string gv, string[] loaders, string dir, List<ModrinthFile> todo, HashSet<string> have, int depth, CancellationToken ct)
    {
        if (depth > MaxDepth)
        {
            throw new BackendException("dependencies of that project are nested too deep");
        }

        var f = await m.LatestAsync(slug, gv, loaders, ct).ConfigureAwait(false) ?? throw new BackendException($"no {dir} version of {slug} for {gv}");
        if (have.Contains(slug) || have.Contains(f.ProjectId) || have.Contains(f.Sha512))
        {
            if (depth == 0)
            {
                throw new BackendException($"{slug} is already in {dir}");
            }

            return;
        }

        have.UnionWith([slug, f.ProjectId]);
        foreach (var dep in f.Requires.Where(d => !have.Contains(d)))
        {
            await ResolveAsync(m, dep, gv, loaders, dir, todo, have, depth + 1, ct).ConfigureAwait(false);
        }

        todo.Add(f);
    }
}
