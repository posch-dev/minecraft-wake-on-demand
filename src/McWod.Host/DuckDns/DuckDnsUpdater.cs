using System.Net;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;
using Microsoft.Extensions.Logging;

namespace McWod.Host.DuckDns;

/// <summary>
/// Keeps the DuckDNS record on our IP, token never logged.
/// </summary>
public sealed partial class DuckDnsUpdater
{
    private const string DefaultEndpoint = "https://www.duckdns.org/update";

    private readonly DuckDnsConfig _cfg;
    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private readonly ILogger<DuckDnsUpdater> _log;
    private readonly string _endpoint;
    private string? _lastIp;

    /// <summary>
    /// Initializes a new instance of the <see cref="DuckDnsUpdater"/> class. Takes the DuckDNS settings and the HTTP client used for the updates.
    /// </summary>
    /// <param name="cfg">The DuckDNS configuration with the domain, the token and the update interval.</param>
    /// <param name="http">The HTTP client for the update requests; the caller sets its timeout.</param>
    /// <param name="time">The clock for event times and the update interval, faked in tests.</param>
    /// <param name="log">The logger for update results, which never receive the token.</param>
    /// <param name="endpoint">The DuckDNS update URL, changed only by tests.</param>
    public DuckDnsUpdater(DuckDnsConfig cfg, HttpClient http, TimeProvider time, ILogger<DuckDnsUpdater> log, string endpoint = DefaultEndpoint)
    {
        _cfg = cfg;
        _http = http;
        _time = time;
        _log = log;
        _endpoint = endpoint;
    }

    /// <summary>
    /// Raised for events worth a notification or a log line: ip_changed and dyndns_failed, and dyndns_updated for the log only.
    /// </summary>
    public event EventHandler<WebhookEvent>? Notable;

    /// <summary>
    /// One update, empty ip = DuckDNS takes the request source.
    /// </summary>
    /// <param name="ct">A token to cancel the update request.</param>
    /// <returns>
    /// A task with true when DuckDNS answers "OK"; otherwise, false.
    /// </returns>
    public async Task<bool> UpdateAsync(CancellationToken ct = default)
    {
        var url = $"{_endpoint}?domains={Uri.EscapeDataString(_cfg.Domain)}&token={Uri.EscapeDataString(_cfg.Token)}&ip=&verbose=true";
        string answer;
        try
        {
            using var resp = await _http.GetAsync(new Uri(url), ct).ConfigureAwait(false);
            answer = (await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false)).Trim();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            LogFailed(_log, e.Message.Replace(_cfg.Token, "***", StringComparison.Ordinal));
            Fail("not reachable");
            return false;
        }

        // verbose answer: OK, ip, ipv6, UPDATED/NOCHANGE
        var lines = answer.Split('\n', StringSplitOptions.TrimEntries);
        if (lines[0] == "OK")
        {
            LogOk(_log, _cfg.Domain);
            Notable?.Invoke(this, new WebhookEvent { Name = "dyndns_updated", Time = _time.GetUtcNow() });
            if (lines.Length > 1 && IPAddress.TryParse(lines[1], out var ip))
            {
                var now = ip.ToString();
                var changed = _lastIp is not null && _lastIp != now;
                _lastIp = now;
                if (changed)
                {
                    Notable?.Invoke(this, new WebhookEvent { Name = "ip_changed", Time = _time.GetUtcNow(), Ip = now });
                }
            }

            return true;
        }

        // KO = bad domain or token, still http 200
        LogRejected(_log, Clean(answer));
        Fail(answer == "KO" ? "invalid token or domain" : "unexpected answer");
        return false;
    }

    /// <summary>
    /// Updates now, then every interval, until cancelled.
    /// </summary>
    /// <param name="ct">A token that stops the update loop.</param>
    /// <returns>
    /// A task that completes when the loop is cancelled.
    /// </returns>
    public Task RunAsync(CancellationToken ct) => BackgroundTask.EveryAsync(TimeSpan.FromHours(_cfg.UpdateIntervalHours), _time, () => UpdateAsync(ct), ct);

    // answer goes to the log, so no control chars and short
    private static string Clean(string s) => new(s.Where(c => !char.IsControl(c)).Take(64).ToArray());

    [LoggerMessage(Level = LogLevel.Information, Message = "DuckDNS updated for {Domain}.duckdns.org")]
    private static partial void LogOk(ILogger logger, string domain);

    [LoggerMessage(Level = LogLevel.Warning, Message = "DuckDNS update failed: {Reason}")]
    private static partial void LogFailed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "DuckDNS update returned: {Answer}")]
    private static partial void LogRejected(ILogger logger, string answer);

    private void Fail(string reason) =>
        Notable?.Invoke(this, new WebhookEvent { Name = "dyndns_failed", Time = _time.GetUtcNow(), Reason = reason });
}
