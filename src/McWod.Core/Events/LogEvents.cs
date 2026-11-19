namespace McWod.Core.Events;

/// <summary>
/// Events that only go to the log and never to a webhook, with their symbols, texts and levels. Webhook events keep their texts in WebhookText.
/// </summary>
public static class LogEvents
{
    /// <summary>
    /// Log levels from the most detailed to the least detailed.
    /// </summary>
    public static readonly string[] Levels = ["debug", "info", "warning", "error"];

    // the rest is info
    private static readonly Dictionary<string, string> NotInfo = new()
    {
        ["ssh_command"] = "debug",
        ["webhook_sent"] = "debug",
        ["dyndns_updated"] = "debug",
        ["ssh_failed"] = "warning",
        ["webhook_failed"] = "warning",
        ["config_rejected"] = "warning",
        ["web_login_failed"] = "warning",
        ["wake_denied_list"] = "warning",
        ["wake_denied_schedule"] = "warning",
        ["hostname_blocked"] = "warning",
        ["ip_rate_limited"] = "warning",
        ["dyndns_failed"] = "warning",
        ["disk_low"] = "warning",
        ["wake_failed"] = "error",
        ["server_crashed"] = "error",
        ["backup_failed"] = "error",
        ["change_failed"] = "error",
    };

    private static readonly Dictionary<string, string> Symbols = new()
    {
        ["player_transferred"] = "↪",
        ["proxy_forwarded"] = "⇄",
        ["wol_sent"] = "↯",
        ["ssh_command"] = "›",
        ["ssh_failed"] = "✗",
        ["dyndns_updated"] = "↻",
        ["webhook_sent"] = "↗",
        ["webhook_failed"] = "✗",
        ["backup_started"] = "◔",
        ["config_reloaded"] = "↻",
        ["config_rejected"] = "✗",
        ["setting_changed"] = "✎",
        ["web_login"] = "→",
        ["web_login_failed"] = "⚠",
        ["mcwod_restart"] = "↻",
    };

    /// <summary>
    /// Returns the log level of an event, info unless the event is listed as another level.
    /// </summary>
    /// <param name="name">The name of the event.</param>
    /// <returns>
    /// The level, one of debug, info, warning or error.
    /// </returns>
    public static string Level(string name) => NotInfo.GetValueOrDefault(name, "info");

    /// <summary>
    /// Returns whether the event is at the given level or above.
    /// </summary>
    /// <param name="name">The name of the event.</param>
    /// <param name="min">The minimum level, one of Levels; an unknown level counts as info.</param>
    /// <returns>
    /// True when the event is at least the given level, so it is shown or kept; otherwise, false.
    /// </returns>
    public static bool AtLeast(string name, string min) => Rank(Level(name)) >= Rank(min);

    /// <summary>
    /// Symbol for the log + dashboard, log-only or webhook event.
    /// </summary>
    /// <param name="name">The name of the event.</param>
    /// <returns>
    /// A single symbol such as ▲.
    /// </returns>
    public static string Symbol(string name) => Symbols.TryGetValue(name, out var s) ? s : WebhookText.Symbol(name);

    /// <summary>
    /// Log line of a log-only event, webhook events go through WebhookText.Message.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <returns>
    /// The plain text without a symbol.
    /// </returns>
    public static string Text(WebhookEvent e) => e.Name switch
    {
        "player_transferred" => $"{e.Player} transferred to {e.Host}",
        "proxy_forwarded" => "Connection passed through to the server",
        "wol_sent" => "Wake-on-LAN sent",
        "ssh_command" => $"SSH {e.Reason}",
        "ssh_failed" => $"SSH failed: {e.Reason}",
        "dyndns_updated" => "DuckDNS updated",
        "webhook_sent" => $"Webhook to {e.Host} sent ({e.Reason})",
        "webhook_failed" => $"Webhook to {e.Host} failed: {e.Reason}",
        "backup_started" => "Backup started",
        "config_reloaded" => "Config reloaded" + (e.Reason is null ? null : $", needs McWOD restart: {e.Reason}"),
        "config_rejected" => $"Config reload rejected, old one kept: {e.Reason}",
        "setting_changed" => $"Setting {e.Reason} ({e.Who})",
        "web_login" => "Web login",
        "web_login_failed" => "Web login failed: wrong password",
        "mcwod_restart" => "McWOD restarting",
        _ => e.Name,
    };

    private static int Rank(string level) => Array.IndexOf(Levels, level) is var i && i >= 0 ? i : 1;
}
