using McWod.Core;
using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Handles datapacks, plugins and mods from modrinth: browsing, adding, updating and removing.
/// </summary>
public sealed class ModrinthAdmin
{
    /// <summary>
    /// Gets the largest search offset, because modrinth stops paging around there.
    /// </summary>
    public const int MaxOffset = 1000;

    /// <summary>
    /// Gets the sort orders the search accepts, as the modrinth API names them.
    /// </summary>
    public static readonly string[] Sorts = ["relevance", "downloads", "newest", "updated"];

    private readonly ModrinthSearch _search;
    private readonly ModrinthDatapacks _packs;
    private readonly AddonPlanner _planner;
    private readonly AddonInstaller _installer;
    private readonly AddonList _addons;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModrinthAdmin"/> class. It needs the shared wrapper access and the datapack admin that remembers where packs came from.
    /// </summary>
    /// <param name="shell">The shared wrapper access.</param>
    /// <param name="datapacks">The datapack admin that lists, removes and remembers the packs.</param>
    /// <param name="modrinth">The modrinth client, or null when every command should fail.</param>
    /// <param name="gameplay">The gameplay admin that knows the version and type of each world.</param>
    internal ModrinthAdmin(AdminShell shell, DatapackAdmin datapacks, ModrinthClient? modrinth, GameplayAdmin gameplay)
    {
        var target = new ModrinthTarget(shell, modrinth, gameplay);
        var names = new ModrinthNames(target);
        _search = new ModrinthSearch(target);
        _packs = new ModrinthDatapacks(target, datapacks);
        _planner = new AddonPlanner(target, datapacks, names);
        _installer = new AddonInstaller(target, datapacks, _planner);
        _addons = new AddonList(target, datapacks, names);
    }

    /// <summary>
    /// Searches modrinth for datapacks that fit the server version, and lists popular packs for an empty text. Sort, category and paging serve a store view.
    /// </summary>
    /// <param name="query">The search text, or an empty string to browse.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="sort">One of <see cref="Sorts"/>.</param>
    /// <param name="category">The modrinth category like magic, or null for all categories.</param>
    /// <param name="offset">The number of hits to skip, from 0 to <see cref="MaxOffset"/>.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with one page of hits.
    /// </returns>
    /// <exception cref="BackendException">The input is bad, the version is unknown or modrinth failed.</exception>
    public Task<List<ModrinthHit>> BrowseAsync(string query, string? version, string sort, string? category, int offset, CancellationToken ct = default) =>
        _search.BrowseAsync(query, version, sort, category, offset, ct);

    /// <summary>
    /// Adds the newest fitting version of a modrinth datapack to a world and remembers its slug and version.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="slug">The modrinth slug of the project.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with the answer of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">The slug is bad, no version fits this server, or the download or hash check failed.</exception>
    public Task<string> AddAsync(string world, string slug, string? version, CancellationToken ct = default) => _packs.AddAsync(world, slug, version, ct);

    /// <summary>
    /// Swaps a modrinth pack for its newest version and keeps its on or off state. The server must be stopped.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The file name of the pack in datapacks/.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with a message for the user about what happened.
    /// </returns>
    /// <exception cref="BackendException">The pack is not from modrinth, the server is running, no version fits or the download failed.</exception>
    public Task<string> UpdateAsync(string world, string name, string? version, CancellationToken ct = default) => _packs.UpdateAsync(world, name, version, ct);

    /// <summary>
    /// Checks every modrinth pack of a world for a newer version.
    /// </summary>
    /// <param name="world">The world directory name, or null for the selected world.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with one entry per modrinth pack that still exists, whose Latest is empty when modrinth knew nothing.
    /// </returns>
    /// <exception cref="BackendException">The world is bad, the version is unknown or the wrapper failed.</exception>
    public Task<List<DatapackUpdate>> UpdatesAsync(string? world, string? version, CancellationToken ct = default) => _packs.UpdatesAsync(world, version, ct);

    /// <summary>
    /// Searches modrinth for plugins or mods that fit the world's version and type. Client-only projects are not offered.
    /// </summary>
    /// <param name="query">The search text, or an empty string to browse.</param>
    /// <param name="world">The world directory name.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="sort">One of <see cref="Sorts"/>.</param>
    /// <param name="category">The modrinth category, or null for all categories.</param>
    /// <param name="offset">The number of hits to skip, from 0 to <see cref="MaxOffset"/>.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with one page of hits.
    /// </returns>
    /// <exception cref="BackendException">The input is bad, the world is vanilla or modrinth failed.</exception>
    public Task<List<ModrinthHit>> BrowseAddonsAsync(string query, string world, string? version, string sort, string? category, int offset, CancellationToken ct = default) =>
        _search.BrowseAddonsAsync(query, world, version, sort, category, offset, ct);

    /// <summary>
    /// Lists the plugins or mods of a world together with where they came from.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with the plugins or mods of the world.
    /// </returns>
    /// <exception cref="BackendException">The world is bad, the world is vanilla or the wrapper failed.</exception>
    public Task<List<AddonInfo>> AddonsAsync(string world, string? version, CancellationToken ct = default) => _addons.AddonsAsync(world, version, ct);

    /// <summary>
    /// Installs the newest fitting version of a plugin or mod, plus the newest fitting version of everything it requires that the world does not have yet. It is all or nothing.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="slug">The modrinth slug of the project.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with a message for the user about what was installed.
    /// </returns>
    /// <exception cref="BackendException">The slug is bad, the project is already installed, no version fits this world, or the download or hash check failed.</exception>
    public Task<string> AddAddonAsync(string world, string slug, string? version, CancellationToken ct = default) => _installer.AddAsync(world, slug, version, ct);

    /// <summary>
    /// Lists what installing a plugin or mod would put into the world, with the project itself last and what it requires before it. Nothing is installed.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="slug">The modrinth slug of the project.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with one "slug version" entry per jar.
    /// </returns>
    /// <exception cref="BackendException">The slug is bad or no version fits this world.</exception>
    public async Task<string[]> AddonPlanAsync(string world, string slug, string? version, CancellationToken ct = default) =>
        [.. (await _planner.PlanAsync(world, slug, version, ct).ConfigureAwait(false)).Todo.Select(ModrinthNaming.Label)];

    /// <summary>
    /// Deletes a plugin or mod after a backup of the world. The server must be stopped.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The file name of the jar.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with the answer of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">The arguments are bad, the server is running or the jar does not exist.</exception>
    public Task<string> RemoveAddonAsync(string world, string name, string? version, CancellationToken ct = default) => _installer.RemoveAsync(world, name, version, ct);

    /// <summary>
    /// Lists the plugins or mods of a world that stop working with a new game version and type, to ask before a switch. A switch to another loader or to vanilla lists all jars. With the same loader only modrinth jars without a version are listed, because jars from elsewhere cannot be checked.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="newVersion">The game version to switch to, like 1.21.4.</param>
    /// <param name="newType">The server type to switch to, or null to keep the current one.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with the jars that would break, which is empty when all of them fit.
    /// </returns>
    /// <exception cref="BackendException">The version is bad or modrinth failed, because a missing answer is no all-clear.</exception>
    public Task<List<AddonInfo>> BreakingAsync(string world, string newVersion, string? newType, string? version, CancellationToken ct = default) =>
        _addons.BreakingAsync(world, newVersion, newType, version, ct);
}
