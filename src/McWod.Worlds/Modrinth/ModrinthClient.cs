using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using McWod.Core;

namespace McWod.Worlds.Modrinth;

/// <summary>
/// Talks to the modrinth API v2 to search datapacks and pick the version that fits a game version.
/// </summary>
public sealed class ModrinthClient
{
    /// <summary>
    /// Gets the base address of the public modrinth API, which tests replace with a local one.
    /// </summary>
    public const string DefaultBase = "https://api.modrinth.com/v2";

    /// <summary>
    /// Gets the number of search hits asked for per request.
    /// </summary>
    public const int PageSize = 20;

    private readonly HttpClient _http;
    private readonly string _base;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModrinthClient"/> class. It takes the HTTP client, the McWOD version and the GitHub repo name for the user agent, and an optional api root that only tests change.
    /// </summary>
    /// <param name="http">The HTTP client, which tests give a fake handler.</param>
    /// <param name="version">The McWOD version, used for the user agent.</param>
    /// <param name="repo">The GitHub owner and name (update.repo), used for the user agent.</param>
    /// <param name="baseUrl">The API root, which only tests change.</param>
    public ModrinthClient(HttpClient http, string version, string repo, string baseUrl = DefaultBase)
    {
        _http = http;
        _base = baseUrl.TrimEnd('/');
        UserAgent = $"McWOD/{version.Split('+')[0]} (https://github.com/{repo})";
    }

    /// <summary>
    /// Gets the user agent that is sent with every request, as modrinth asks for, in the form name/version (url).
    /// </summary>
    public string UserAgent { get; }

    /// <summary>
    /// Searches datapacks that support a game version.
    /// </summary>
    /// <param name="query">The search text, or empty to browse.</param>
    /// <param name="gameVersion">The game version, such as 1.21.4.</param>
    /// <param name="sort">The Modrinth sort index: relevance, downloads, follows, newest or updated.</param>
    /// <param name="category">The only category to search in, or null for all categories.</param>
    /// <param name="offset">The number of hits to skip, for the next page.</param>
    /// <param name="loaders">The loaders (paper, fabric and so on) whose plugins or mods are searched with client-only ones left out, or null to search datapacks.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with up to <see cref="PageSize"/> hits.
    /// </returns>
    /// <exception cref="BackendException">Thrown when Modrinth is unreachable or gave an odd answer.</exception>
    public async Task<List<ModrinthHit>> SearchAsync(string query, string gameVersion, string sort = "relevance", string? category = null, int offset = 0, string[]? loaders = null, CancellationToken ct = default)
    {
        var kind = loaders is null ? "[\"categories:datapack\"]" : $"[\"project_type:mod\",\"project_type:plugin\"],[{string.Join(',', loaders.Select(l => $"\"categories:{l}\""))}],[\"server_side:required\",\"server_side:optional\"]";
        var facets = $"[{kind},[\"versions:{gameVersion}\"]" + (category is null ? "]" : $",[\"categories:{category}\"]]");
        var path = string.Create(CultureInfo.InvariantCulture, $"/search?limit={PageSize}&offset={offset}&index={sort}&query={Uri.EscapeDataString(query)}&facets={Uri.EscapeDataString(facets)}");
        var reply = await GetAsync(path, false, ModrinthJsonContext.Default.ModrinthSearchReply, ct).ConfigureAwait(false);
        return (reply?.Hits ?? throw new BackendException("modrinth: no hits in the answer"))
            .ConvertAll(h => new ModrinthHit
            {
                Slug = h.Slug ?? string.Empty,
                Name = h.Title ?? string.Empty,
                Downloads = h.Downloads ?? 0,
                Summary = h.Description ?? string.Empty,
                Author = h.Author ?? string.Empty,
                IconUrl = h.IconUrl ?? string.Empty,
            });
    }

    /// <summary>
    /// Returns the newest release of a datapack for a game version, or else the newest beta or alpha, or null when there is none.
    /// </summary>
    /// <param name="slug">The Modrinth project slug.</param>
    /// <param name="gameVersion">The game version, such as 1.21.4.</param>
    /// <param name="loaders">The Modrinth loaders, or null to look for datapacks.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the file to download, or null when there is no datapack version for that game version or no such project.
    /// </returns>
    /// <exception cref="BackendException">Thrown when Modrinth is unreachable or gave an odd answer.</exception>
    public async Task<ModrinthFile?> LatestAsync(string slug, string gameVersion, string[]? loaders = null, CancellationToken ct = default)
    {
        var all = await GetAsync($"/project/{Uri.EscapeDataString(slug)}/version?include_changelog=false&loaders={Uri.EscapeDataString($"[{string.Join(',', (loaders ?? ["datapack"]).Select(l => $"\"{l}\""))}]")}&game_versions={Uri.EscapeDataString($"[\"{gameVersion}\"]")}", true, ModrinthJsonContext.Default.ListModrinthVersion, ct).ConfigureAwait(false);
        if (all is null)
        {
            return null;
        }

        // api lists newest first
        var v = all.Find(x => x.VersionType == "release") ?? all.FirstOrDefault();
        if (v?.Files is not { Count: > 0 } files)
        {
            return null;
        }

        var f = files.Find(x => x.Primary == true) ?? files[0];
        var sha = f.Hashes is not null && f.Hashes.TryGetValue("sha512", out var h) ? h.ToLowerInvariant() : string.Empty;
        return sha.Length == 0 || string.IsNullOrEmpty(f.Url)
            ? throw new BackendException("modrinth gave no sha512 or url for that version")
            : new() { Slug = slug, ProjectId = v.ProjectId ?? slug, VersionId = v.Id ?? string.Empty, VersionNumber = v.VersionNumber ?? string.Empty, FileName = f.FileName ?? string.Empty, Url = f.Url, Sha512 = sha, Requires = [.. (v.Dependencies ?? []).Where(d => d.DependencyType == "required" && !string.IsNullOrEmpty(d.ProjectId)).Select(d => d.ProjectId!)] };
    }

    /// <summary>
    /// Returns the projects that the given files belong to.
    /// </summary>
    /// <param name="sha512">The hashes of the files as lowercase hex.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the project ids; files that Modrinth does not know are left out.
    /// </returns>
    /// <exception cref="BackendException">Thrown when Modrinth is unreachable or gave an odd answer.</exception>
    public async Task<List<string>> ProjectsAsync(IEnumerable<string> sha512, CancellationToken ct = default)
    {
        var body = $"{{\"algorithm\":\"sha512\",\"hashes\":[{string.Join(',', sha512.Select(h => $"\"{h}\""))}]}}";
        var found = await GetAsync("/version_files", false, ModrinthJsonContext.Default.DictionaryStringModrinthVersion, ct, body).ConfigureAwait(false);
        return [.. (found ?? []).Values.Select(v => v.ProjectId).OfType<string>()];
    }

    /// <summary>
    /// Returns the display names of projects, asked in one request.
    /// </summary>
    /// <param name="idsOrSlugs">The project ids or slugs.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the title by id and by slug; projects that Modrinth does not know are left out.
    /// </returns>
    /// <exception cref="BackendException">Thrown when Modrinth is unreachable or gave an odd answer.</exception>
    public async Task<Dictionary<string, string>> NamesAsync(IEnumerable<string> idsOrSlugs, CancellationToken ct = default)
    {
        var ids = Uri.EscapeDataString($"[{string.Join(',', idsOrSlugs.Distinct(StringComparer.Ordinal).Select(i => $"\"{i}\""))}]");
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in await GetAsync($"/projects?ids={ids}", false, ModrinthJsonContext.Default.ListModrinthProject, ct).ConfigureAwait(false) ?? [])
        {
            if (!string.IsNullOrEmpty(p.Title))
            {
                names[p.Id ?? p.Title] = p.Title;
                names[p.Slug ?? p.Title] = p.Title;
            }
        }

        return names;
    }

    // notFound404: 404 gives null (unknown slug), else it throws; a body makes it a POST
    private async Task<T?> GetAsync<T>(string path, bool notFound404, JsonTypeInfo<T> type, CancellationToken ct, string? body = null)
        where T : class
    {
        try
        {
            using var req = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, _base + path);
            req.Content = body is null ? null : new StringContent(body, Encoding.UTF8, "application/json");
            req.Headers.UserAgent.ParseAdd(UserAgent);
            using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
            if (notFound404 && res.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }

            return res.IsSuccessStatusCode
                ? await JsonSerializer.DeserializeAsync(await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), type, ct).ConfigureAwait(false)
                : throw new BackendException(string.Create(CultureInfo.InvariantCulture, $"modrinth answered {(int)res.StatusCode}"));
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new BackendException("modrinth: " + e.Message, e);
        }
    }
}
