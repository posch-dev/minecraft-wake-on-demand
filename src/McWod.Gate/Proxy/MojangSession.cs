using System.Text.Json;

namespace McWod.Gate.Proxy;

/// <summary>
/// Asks the Mojang session server whether the client really joined with this server hash.
/// </summary>
/// <param name="http">HTTP client used for the call, tests pass one with a fake handler.</param>
/// <param name="baseUrl">Session server root URL without trailing slash.</param>
public sealed class MojangSession(HttpClient http, string baseUrl = "https://sessionserver.mojang.com")
{
    /// <summary>
    /// Asks the session server's hasJoined endpoint whether the player really joined with this server hash.
    /// </summary>
    /// <param name="name">Player name from Login Start, URL-escaped for the query.</param>
    /// <param name="serverHash">Server id hash built from the shared secret and the server public key.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>
    /// The account name as Mojang knows it, or null when not verified (HTTP 204); throws when Mojang cannot be asked.
    /// </returns>
    public async Task<string?> HasJoinedAsync(string name, string serverHash, CancellationToken ct)
    {
        using var r = await http.GetAsync($"{baseUrl}/session/minecraft/hasJoined?username={Uri.EscapeDataString(name)}&serverId={Uri.EscapeDataString(serverHash)}", ct).ConfigureAwait(false);
        if (r.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return null;
        }

        r.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        return doc.RootElement.GetProperty("name").GetString();
    }
}
