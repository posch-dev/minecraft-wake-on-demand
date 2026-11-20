using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using McWod.Core.Config;
using McWod.Core.Events;

namespace McWod.Notify.Webhook;

/// <summary>
/// Builds the HTTP request for a Discord, ntfy or JSON target.
/// </summary>
public static class WebhookPayload
{
    /// <summary>
    /// Builds the POST request for one event in the target format (discord, ntfy or json).
    /// </summary>
    /// <param name="cfg">Target with URL, format, style and optional token.</param>
    /// <param name="f">Optional fields the target wants in the message.</param>
    /// <param name="e">Event to send.</param>
    /// <returns>
    /// A request ready to send, caller disposes it.
    /// </returns>
    public static HttpRequestMessage Build(WebhookConfig cfg, ISet<string> f, WebhookEvent e)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, cfg.Url);
        switch (cfg.Format)
        {
            case "ntfy":
                // emoji style = ntfy tag, the body stays plain
                req.Content = new StringContent(cfg.Style == "emoji" ? WebhookText.Message(e, f) : WebhookText.Styled(e, f, cfg.Style), Encoding.UTF8, "text/plain");
                req.Headers.Add("Title", WebhookText.Title(e.Name));
                req.Headers.Add("Priority", WebhookText.Priority(e.Name).ToString(CultureInfo.InvariantCulture));
                if (cfg.Style == "emoji")
                {
                    req.Headers.Add("Tags", WebhookText.Tag(e.Name));
                }

                if (cfg.Token.Length > 0)
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cfg.Token);
                }

                break;
            case "json":
                req.Content = Json(Body(e, f));
                break;
            default:
                req.Content = Json(Discord(e, f, cfg.Style));
                break;
        }

        return req;
    }

    private static string Iso(DateTimeOffset t) => t.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static StringContent Json(string s) => new(s, Encoding.UTF8, "application/json");

    private static string Discord(WebhookEvent e, ISet<string> f, string style)
    {
        var title = WebhookText.Styled(e, f, style);
        var embed = new DiscordEmbed(title.Length > 250 ? title[..250] : title, WebhookText.Color(e.Name), Iso(e.Time), new("McWOD"));
        return JsonSerializer.Serialize(new DiscordMessage(new([]), [embed]), WebhookJsonContext.Default.DiscordMessage);
    }

    // event + time always, then the enabled fields that have a value, then message
    private static string Body(WebhookEvent e, ISet<string> f)
    {
        var seconds = f.Contains("duration") && e.Duration is { } d ? (long?)d.TotalSeconds : null;
        var who = f.Contains("who") ? e.Who : null;
        var stopped = e.Name is "server_stopped";
        var online = f.Contains("players") ? e.Online : null;
        var version = f.Contains("version");
        var body = new WebhookBody
        {
            Event = e.Name,
            Time = Iso(e.Time),
            Player = e.Player,
            Host = e.Host,
            StoppedBy = stopped ? who : null,
            WokenBy = stopped ? null : who,
            BootSeconds = e.Name is "server_online" or "wake_failed" ? seconds : null,
            PlaySeconds = e.Name is "player_leave" ? seconds : null,
            SleepInSeconds = e.Name is "sleep_soon" ? seconds : null,
            UptimeSeconds = e.Name is not ("server_online" or "wake_failed" or "player_leave" or "sleep_soon") ? seconds : null,
            PlayersOnline = online,
            PlayersMax = online is not null && e.Max > 0 ? e.Max : null,
            Until = f.Contains("time") ? e.Until : null,
            RetrySeconds = f.Contains("retry") && e.Retry is { } r ? (long)Math.Ceiling(r.TotalSeconds) : null,
            Reason = f.Contains("reason") ? e.Reason : null,
            Version = version ? e.Version : null,
            CurrentVersion = version ? e.CurrentVersion : null,
            Ip = f.Contains("ip") ? e.Ip : null,
            Message = WebhookText.Message(e, f),
        };
        return JsonSerializer.Serialize(body, WebhookJsonContext.Default.WebhookBody);
    }
}
