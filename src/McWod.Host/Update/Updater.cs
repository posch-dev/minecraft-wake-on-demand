using System.Text.Json;
using System.Text.RegularExpressions;
using McWod.Host.Install;

namespace McWod.Host.Update;

/// <summary>
/// Mcwod update: is there a newer release, then the root helper fetches, checks, swaps and rolls back if needed.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed partial class Updater
{
    /// <summary>
    /// Hint shown to users of the container image, who update by pulling a new image instead.
    /// </summary>
    internal const string ContainerHint = "McWOD runs in a container, the binary is part of the image. Update the image instead: set the new version in docker-compose.yml, then docker compose pull && docker compose up -d";

    private readonly HttpClient _http;
    private readonly ISystem _sys;
    private readonly string _repo;
    private readonly string _current;
    private readonly string _api;

    /// <summary>
    /// Initializes a new instance of the <see cref="Updater"/> class. Takes the HTTP client for the release source, the system access and the running version.
    /// </summary>
    /// <param name="http">The HTTP client for requests to the release source.</param>
    /// <param name="sys">The host system, used for the root check, the own path, file checks and systemctl.</param>
    /// <param name="repo">The repository from the update.repo setting, in the form owner/name.</param>
    /// <param name="current">The version that is running, such as 1.2.3.</param>
    /// <param name="env">The lookup for environment variables; tests use it to set MCWOD_API_BASE, which install.sh also reads.</param>
    public Updater(HttpClient http, ISystem sys, string repo, string current, Func<string, string?>? env = null)
    {
        env ??= Environment.GetEnvironmentVariable;
        _http = http;
        _sys = sys;
        _repo = repo;
        _current = current;
        _api = env("MCWOD_API_BASE") is { Length: > 0 } a ? a : "https://api.github.com";
    }

    /// <summary>
    /// Gets a value indicating whether docker (/.dockerenv) or podman (/run/.containerenv) is present.
    /// </summary>
    public bool InContainer => _sys.Exists("/.dockerenv") || _sys.Exists("/run/.containerenv");

    /// <summary>
    /// Remembers the running version in a file, for the updated webhook after a restart.
    /// </summary>
    /// <param name="file">The .mcwod-version file next to config.yml.</param>
    /// <param name="current">The version that is running.</param>
    /// <returns>
    /// True when the file held another version; otherwise, false, also on the first run.
    /// </returns>
    public static bool RecordVersion(string file, string current)
    {
        try
        {
            var old = File.Exists(file) ? File.ReadAllText(file).Trim() : null;
            if (old != current)
            {
                File.WriteAllText(file, current + "\n");
            }

            return old is { Length: > 0 } && old != current;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false; // read-only dir: just no updated event
        }
    }

    /// <summary>
    /// Asks the release source whether a newer version exists. Returns its version, or null when there is none.
    /// </summary>
    /// <param name="ct">A token to cancel the request.</param>
    /// <returns>
    /// A task with the newer version without the leading v, or null when McWOD is up to date.
    /// </returns>
    /// <exception cref="HttpRequestException">
    /// GitHub is not reachable, or there is no usable release.
    /// </exception>
    public async Task<string?> CheckAsync(CancellationToken ct) => await NewerAsync(ct).ConfigureAwait(false) is { } r ? r.Version : null;

    /// <summary>
    /// "is there an update?" with the date and the page of the changes.
    /// </summary>
    /// <param name="ct">A token to cancel the request.</param>
    /// <returns>
    /// A task with the newer release, or null when McWOD is up to date.
    /// </returns>
    /// <exception cref="HttpRequestException">
    /// GitHub is not reachable, or there is no usable release.
    /// </exception>
    public async Task<ReleaseInfo?> NewerAsync(CancellationToken ct)
    {
        var (tag, published) = await LatestAsync(ct).ConfigureAwait(false);
        return IsNewer(tag, _current) ? new ReleaseInfo(tag.TrimStart('v'), published, $"https://github.com/{_repo}/releases/tag/{tag}") : null;
    }

    /// <summary>
    /// "update now": latest release through the helper, the one swap for sudo mcwod update and McWOD's requests.
    /// </summary>
    /// <param name="say">The callback that receives each progress line.</param>
    /// <param name="ct">A token to cancel the release lookup.</param>
    /// <returns>
    /// A task with true when McWOD was updated or is already up to date; otherwise, false.
    /// </returns>
    public async Task<bool> UpdateAsync(Action<string> say, CancellationToken ct)
    {
        if (InContainer)
        {
            say(ContainerHint);
            return false;
        }

        say("Looking up the latest release...");
        string tag;
        try
        {
            tag = await LatestTagAsync(ct).ConfigureAwait(false);
        }
        catch (HttpRequestException e)
        {
            say($"ERROR: Could not find a release to download: {e.Message}");
            return false;
        }

        if (!IsNewer(tag, _current))
        {
            say($"McWOD {_current} is up to date (latest release {tag}).");
            return true;
        }

        say($"Latest release: {tag}, installed: {_current}");
        if (!_sys.IsRoot)
        {
            say($"Run: sudo {_sys.SelfPath} update");
            return false;
        }

        // a helper from before this version does not know "update", so it is renewed first
        return new Installer(_sys, say).InstallHelper() && _sys.Run("/bin/sh", Installer.HelperScript, "update", tag.TrimStart('v')) == 0;
    }

    /// <summary>
    /// Tag newer than the running version? v prefix and -rc/+commit parts ignored.
    /// </summary>
    /// <param name="tag">The release tag, such as v1.2.3.</param>
    /// <param name="current">The version that is running.</param>
    /// <returns>
    /// True when the tag is newer than the running version; otherwise, false.
    /// </returns>
    internal static bool IsNewer(string tag, string current) =>
        Parse(tag) is { } t && (Parse(current) is not { } c || t > c);

    private static Version? Parse(string v) =>
        Version.TryParse(v.TrimStart('v').Split('-', '+')[0], out var x) ? x : null;

    [GeneratedRegex("^v?[0-9A-Za-z._-]+$")]
    private static partial Regex TagName();

    private async Task<string> LatestTagAsync(CancellationToken ct) => (await LatestAsync(ct).ConfigureAwait(false)).Tag;

    private async Task<(string Tag, DateTimeOffset? Published)> LatestAsync(CancellationToken ct)
    {
        string? tag;
        DateTimeOffset? published = null;
        try
        {
            using var req = Request($"{_api}/repos/{_repo}/releases/latest");
            using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            tag = doc.RootElement.TryGetProperty("tag_name", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            published = doc.RootElement.TryGetProperty("published_at", out var p) && p.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(p.GetString(), System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : null;
        }
        catch (JsonException)
        {
            tag = null;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new HttpRequestException("timeout");
        }

        // tag goes into the download URL
        return tag is not null && TagName().IsMatch(tag) ? (tag, published) : throw new HttpRequestException("no usable tag_name in the release");
    }

    // GitHub API refuses requests without a User-Agent
    private HttpRequestMessage Request(string url)
    {
        var r = new HttpRequestMessage(HttpMethod.Get, url);
        r.Headers.UserAgent.ParseAdd($"mcwod/{_current.Split('+')[0]}");
        return r;
    }
}
