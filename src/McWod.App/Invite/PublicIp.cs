using System.Net;
using System.Net.Sockets;
using McWod.Minecraft.Server;

namespace McWod.App.Invite;

/// <summary>
/// Looks up the public IPv4 as seen from outside by asking ipify, and keeps the answer for ten minutes.
/// </summary>
public sealed class PublicIp
{
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);
    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private readonly string _url;
    private string? _ip;
    private DateTimeOffset _until;

    /// <summary>
    /// Initializes a new instance of the <see cref="PublicIp"/> class. It needs an HTTP client, a time provider and optionally the lookup URL.
    /// </summary>
    /// <param name="http">The HTTP client, replaced by a fake handler in tests.</param>
    /// <param name="time">The clock used for the cache.</param>
    /// <param name="url">The URL of the service that answers with the IP as plain text.</param>
    public PublicIp(HttpClient http, TimeProvider time, string url = "https://api.ipify.org")
    {
        _http = http;
        _time = time;
        _url = url;
    }

    /// <summary>
    /// Returns the cached address, where only failures are asked again at once, or null if it could not be found.
    /// </summary>
    /// <param name="ct">The token that cancels the lookup.</param>
    /// <returns>
    /// The IPv4 address as text, or null when it could not be found.
    /// </returns>
    public async Task<string?> GetAsync(CancellationToken ct)
    {
        if (_ip is not null && _time.GetUtcNow() < _until)
        {
            return _ip;
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Limit);
            using var res = await GameVersions.GetAsync(_http, _url, HttpCompletionOption.ResponseContentRead, cts.Token);
            var ip = res.IsSuccessStatusCode ? Valid((await res.Content.ReadAsStringAsync(cts.Token)).Trim()) : null;
            if (ip is not null)
            {
                (_ip, _until) = (ip, _time.GetUtcNow() + Keep);
            }

            return ip;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>
    /// Returns the text if it is a dotted public IPv4 and nothing else, otherwise null.
    /// </summary>
    /// <param name="text">The body of the service answer.</param>
    /// <returns>
    /// The text, or null when it is not a public IPv4 address.
    /// </returns>
    internal static string? Valid(string text)
    {
        if (!IPAddress.TryParse(text, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork || ip.ToString() != text)
        {
            return null;
        }

        var b = ip.GetAddressBytes();
        var local = b[0] is 0 or 10 or 127 or >= 224 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254) || (b[0] == 100 && b[1] is >= 64 and <= 127);
        return local ? null : text;
    }
}
