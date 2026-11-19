using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using McWod.Core;

namespace McWod.Minecraft.Server;

/// <summary>
/// Lists the release versions per server type, taken from the same lists the container image uses. Lists are cached for an hour and the last good list is also kept on disk.
/// </summary>
public sealed partial class GameVersions
{
    /// <summary>
    /// Address of the Mojang version manifest, used for vanilla and Forge.
    /// </summary>
    public const string MojangUrl = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";

    /// <summary>
    /// Address of the list of Paper builds.
    /// </summary>
    public const string PaperUrl = "https://fill.papermc.io/v3/projects/paper";

    /// <summary>
    /// Address of the list of Fabric game versions.
    /// </summary>
    public const string FabricUrl = "https://meta.fabricmc.net/v2/versions/game";

    private static readonly Version Oldest = new(1, 7, 10);

    private static readonly TimeSpan Ttl = TimeSpan.FromHours(1);
    private static readonly TimeSpan JavaLimit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Retry = TimeSpan.FromMinutes(5);

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, VersionList> _cache = new();
    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private readonly string? _file;
    private bool _loaded;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameVersions"/> class. Takes the HTTP client for the version lists and an optional time provider for the cache.
    /// </summary>
    /// <param name="http">The HTTP client; tests pass one with a fake handler.</param>
    /// <param name="time">The clock; tests pass a fake, and null uses the system clock.</param>
    /// <param name="dir">The folder for game-versions.json holding the last good lists, or null to keep them in memory only.</param>
    public GameVersions(HttpClient http, TimeProvider? time = null, string? dir = null)
    {
        _http = http;
        _time = time ?? TimeProvider.System;
        _file = dir is null ? null : Path.Combine(dir, "game-versions.json");
    }

    /// <summary>
    /// First x.y[.z] in a version name ("Paper 1.21.4" too).
    /// </summary>
    /// <param name="name">The version text to parse.</param>
    /// <returns>
    /// The parsed version, or null for snapshots, LATEST and the like.
    /// </returns>
    public static Version? ParseVersion(string? name) =>
        name is not null && InName().Match(name) is { Success: true } m ? Version.Parse(m.Value) : null;

    /// <summary>
    /// Returns the address of the version list for the server type.
    /// </summary>
    /// <param name="type">The server type.</param>
    /// <returns>
    /// The address of the version list; types that share a list return the same address.
    /// </returns>
    public static string UrlFor(string type) => type switch
    {
        "PAPER" => PaperUrl,
        "FABRIC" => FabricUrl,
        _ => MojangUrl,
    };

    /// <summary>
    /// GET with McWOD's user agent, shared with the downloads from Mojang.
    /// </summary>
    /// <param name="http">The HTTP client to use.</param>
    /// <param name="url">The server address.</param>
    /// <param name="completion">When the operation counts as complete.</param>
    /// <param name="ct">The token to cancel the operation.</param>
    /// <param name="range">The byte range to request, or null for the whole file.</param>
    /// <returns>
    /// The HTTP response; its status code is not checked.
    /// </returns>
    public static async Task<HttpResponseMessage> GetAsync(HttpClient http, string url, HttpCompletionOption completion, CancellationToken ct, RangeHeaderValue? range = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Range = range;
        req.Headers.UserAgent.ParseAdd("McWOD");
        return await http.SendAsync(req, completion, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Returns the game versions the server type can run, newest first.
    /// </summary>
    /// <param name="type">The server type: VANILLA, PAPER, FABRIC or FORGE.</param>
    /// <param name="ct">The token to cancel the operation.</param>
    /// <returns>
    /// LATEST first, then the versions newest first.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the version list is unreachable or the answer is malformed.</exception>
    public async Task<IReadOnlyList<string>> ListAsync(string type, CancellationToken ct = default)
    {
        var url = UrlFor(type);
        LoadDisk();
        var now = _time.GetUtcNow();
        _cache.TryGetValue(url, out var old);
        if (old is not null && now - old.At < Ttl)
        {
            return old.List;
        }

        try
        {
            using var res = await GetAsync(_http, url, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                throw new BackendException($"version list answered {(int)res.StatusCode}");
            }

            using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
            var fresh = new VersionList { At = now, List = [.. Release(Names(url, doc.RootElement))] };
            _cache[url] = fresh;
            SaveDisk();
            return fresh.List;
        }
        catch (Exception e) when (e is BackendException or HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            if (old is not null)
            {
                // source down: keep the last good list, ask again in a few minutes
                _cache[url] = new VersionList { At = now - Ttl + Retry, List = old.List };
                return old.List;
            }

            throw e as BackendException ?? new BackendException("version list: " + e.Message, e);
        }
    }

    /// <summary>
    /// Why a version does not exist for a type, from the same list the dropdown shows.
    /// </summary>
    /// <param name="type">The server type: VANILLA, PAPER, FABRIC or FORGE.</param>
    /// <param name="version">The version, like 1.21.4; LATEST always passes.</param>
    /// <param name="ct">The token to cancel the operation.</param>
    /// <returns>
    /// The reason the version is refused, or null when it is acceptable or the list is unreachable (the start then decides).
    /// </returns>
    public async Task<string?> RefuseAsync(string type, string version, CancellationToken ct = default)
    {
        if (version == "LATEST")
        {
            return null;
        }

        try
        {
            return (await ListAsync(type, ct).ConfigureAwait(false)).Contains(version) ? null : $"{version} does not exist for {type}";
        }
        catch (BackendException)
        {
            return null;
        }
    }

    /// <summary>
    /// Java major version Mojang names for a release or snapshot.
    /// </summary>
    /// <param name="version">The version, like 1.21.4; LATEST gives null.</param>
    /// <param name="ct">The token to cancel the operation.</param>
    /// <returns>
    /// The major Java version, or null when the version is unknown or Mojang is unreachable (the wrapper's table then decides).
    /// </returns>
    public async Task<int?> JavaAsync(string version, CancellationToken ct = default)
    {
        // own limit so a missing internet does not hold up setting a version
        using var limit = new CancellationTokenSource(JavaLimit, _time);
        using var both = CancellationTokenSource.CreateLinkedTokenSource(ct, limit.Token);
        try
        {
            using var manifest = await MojangRelease.GetJsonAsync(_http, MojangUrl, both.Token).ConfigureAwait(false);
            var url = manifest.RootElement.GetProperty("versions").EnumerateArray().FirstOrDefault(v => v.GetProperty("id").GetString() == version);
            if (url.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            using var json = await MojangRelease.GetJsonAsync(_http, url.GetProperty("url").GetString()!, both.Token).ConfigureAwait(false);
            return json.RootElement.GetProperty("javaVersion").GetProperty("majorVersion").GetInt32();
        }
        catch (Exception e) when (!ct.IsCancellationRequested && MojangRelease.IsExpected(e))
        {
            return null;
        }
    }

    /// <summary>
    /// Keeps plain releases from 1.7.10 up, newest first, LATEST on top.
    /// </summary>
    /// <param name="names">The version names in any order.</param>
    /// <returns>
    /// The release versions for the dropdown.
    /// </returns>
    internal static IReadOnlyList<string> Release(IEnumerable<string> names) =>
    [
        "LATEST",
        .. names.Where(n => Plain().IsMatch(n) && Version.Parse(n) >= Oldest).Distinct().OrderByDescending(Version.Parse),
    ];

    private static IEnumerable<string> Names(string url, JsonElement root) => url switch
    {
        PaperUrl => root.GetProperty("versions").EnumerateObject().SelectMany(g => g.Value.EnumerateArray().Select(v => v.GetString()!)),
        FabricUrl => root.EnumerateArray().Where(v => v.GetProperty("stable").GetBoolean()).Select(v => v.GetProperty("version").GetString()!),
        _ => root.GetProperty("versions").EnumerateArray().Where(v => v.GetProperty("type").GetString() == "release").Select(v => v.GetProperty("id").GetString()!),
    };

    [GeneratedRegex(@"^\d{1,2}\.\d{1,2}(\.\d{1,2})?$")]
    private static partial Regex Plain();

    [GeneratedRegex(@"\d+\.\d+(\.\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex InName();

    // lists saved by an earlier run, read once; a broken file counts as none
    private void LoadDisk()
    {
        if (_file is null || _loaded)
        {
            return;
        }

        _loaded = true;
        try
        {
            foreach (var (url, v) in JsonSerializer.Deserialize(File.ReadAllText(_file), VersionsJsonContext.Default.DictionaryStringVersionList) ?? [])
            {
                _cache.TryAdd(url, v);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
        }
    }

    private void SaveDisk()
    {
        if (_file is null)
        {
            return;
        }

        try
        {
            OwnerOnlyFile.Replace(_file, JsonSerializer.Serialize(new Dictionary<string, VersionList>(_cache), VersionsJsonContext.Default.DictionaryStringVersionList));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
