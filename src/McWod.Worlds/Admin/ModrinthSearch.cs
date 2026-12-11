using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Searches modrinth for datapacks, plugins and mods that fit the server.
/// </summary>
internal sealed partial class ModrinthSearch
{
    private readonly ModrinthTarget _target;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModrinthSearch"/> class. It asks modrinth through the client of the given target.
    /// </summary>
    /// <param name="target">The target that supplies the client, version and type.</param>
    internal ModrinthSearch(ModrinthTarget target) => _target = target;

    /// <summary>
    /// Searches datapacks that fit the server version.
    /// </summary>
    /// <param name="query">The search text, or an empty string to browse.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="sort">One of <see cref="ModrinthAdmin.Sorts"/>.</param>
    /// <param name="category">The modrinth category, or null for all categories.</param>
    /// <param name="offset">The number of hits to skip.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with one page of hits.
    /// </returns>
    /// <exception cref="BackendException">The input is bad, the version is unknown or modrinth failed.</exception>
    internal async Task<List<ModrinthHit>> BrowseAsync(string query, string? version, string sort, string? category, int offset, CancellationToken ct)
    {
        var m = _target.Client();
        query = CheckSearch(query, sort, category, offset);
        return await m.SearchAsync(query, await _target.GameVersionAsync(version, ct).ConfigureAwait(false), sort, category, offset, ct: ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Searches plugins or mods that fit the world's version and type.
    /// </summary>
    /// <param name="query">The search text, or an empty string to browse.</param>
    /// <param name="world">The world directory name.</param>
    /// <param name="version">The server version name, or null to ask env.VERSION.</param>
    /// <param name="sort">One of <see cref="ModrinthAdmin.Sorts"/>.</param>
    /// <param name="category">The modrinth category, or null for all categories.</param>
    /// <param name="offset">The number of hits to skip.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with one page of hits.
    /// </returns>
    /// <exception cref="BackendException">The input is bad, the world is vanilla or modrinth failed.</exception>
    internal async Task<List<ModrinthHit>> BrowseAddonsAsync(string query, string world, string? version, string sort, string? category, int offset, CancellationToken ct)
    {
        var m = _target.Client();
        AdminShell.CheckWorld(world);
        query = CheckSearch(query, sort, category, offset);
        var (gv, type) = await _target.BuildAsync(world, version, ct).ConfigureAwait(false);
        return await m.SearchAsync(query, gv, sort, category, offset, ModrinthNaming.AddonKind(type).Loaders, ct).ConfigureAwait(false);
    }

    private static string CheckSearch(string query, string sort, string? category, int offset)
    {
        query = query.Trim();
        return query.Length > 100 || query.Any(char.IsControl) || !ModrinthAdmin.Sorts.Contains(sort) || (category is not null && !Category().IsMatch(category)) || offset is < 0 or > ModrinthAdmin.MaxOffset
            ? throw new BackendException("bad search text")
            : query;
    }

    [GeneratedRegex("^[a-z][a-z-]{1,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex Category();
}
