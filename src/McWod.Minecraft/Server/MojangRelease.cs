using System.Net.Http.Headers;
using System.Text.Json;

namespace McWod.Minecraft.Server;

/// <summary>
/// Finds the newest Minecraft release and its files, for everything McWOD takes from Mojang.
/// </summary>
public static class MojangRelease
{
    /// <summary>
    /// Version json of the newest release: id, downloads, assetIndex.
    /// </summary>
    /// <param name="http">The HTTP client to use.</param>
    /// <param name="ct">The token to cancel the operation.</param>
    /// <returns>
    /// The parsed JSON document.
    /// </returns>
    public static async Task<JsonDocument> LatestAsync(HttpClient http, CancellationToken ct)
    {
        using var manifest = await GetJsonAsync(http, GameVersions.MojangUrl, ct).ConfigureAwait(false);
        var release = manifest.RootElement.GetProperty("latest").GetProperty("release").GetString();
        var url = manifest.RootElement.GetProperty("versions").EnumerateArray().First(v => v.GetProperty("id").GetString() == release).GetProperty("url").GetString()!;
        return await GetJsonAsync(http, url, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Downloads the address and parses the response as JSON.
    /// </summary>
    /// <param name="http">The HTTP client to use.</param>
    /// <param name="url">The server address.</param>
    /// <param name="ct">The token to cancel the operation.</param>
    /// <returns>
    /// The parsed JSON document.
    /// </returns>
    public static async Task<JsonDocument> GetJsonAsync(HttpClient http, string url, CancellationToken ct)
    {
        using var res = await GetAsync(http, url, ct).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Answer as soon as its headers are there, throws when it is not a success.
    /// </summary>
    /// <param name="http">The HTTP client to use.</param>
    /// <param name="url">The server address.</param>
    /// <param name="ct">The token to cancel the operation.</param>
    /// <param name="range">The byte range to request, or null for the whole file.</param>
    /// <returns>
    /// The HTTP response.
    /// </returns>
    public static async Task<HttpResponseMessage> GetAsync(HttpClient http, string url, CancellationToken ct, RangeHeaderValue? range = null) =>
        (await GameVersions.GetAsync(http, url, HttpCompletionOption.ResponseHeadersRead, ct, range).ConfigureAwait(false)).EnsureSuccessStatusCode();

    /// <summary>
    /// No network, odd answer or disk trouble: try again later.
    /// </summary>
    /// <param name="e">The exception that was thrown.</param>
    /// <returns>
    /// True when the exception is an expected failure; otherwise, false, which indicates a bug.
    /// </returns>
    public static bool IsExpected(Exception e) =>
        e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or InvalidDataException or IOException or UnauthorizedAccessException or TaskCanceledException;
}
