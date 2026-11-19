using System.Globalization;
using McWod.Core.Config;

namespace McWod.Core.Events;

/// <summary>
/// Event table (symbols, ntfy bits, colors) and the message texts.
/// </summary>
public static class WebhookText
{
    /// <summary>
    /// Fields that are on when webhooks[].fields is empty.
    /// </summary>
    public static readonly IReadOnlyCollection<string> DefaultFields = ["who", "duration", "players", "time", "retry", "reason"];

    /// <summary>
    /// Names of all optional message parts a webhook can show.
    /// </summary>
    public static readonly IReadOnlyCollection<string> AllFields = [.. DefaultFields, "version", "ip"];

    // colors
    private const int Green = 0x2ECC71;
    private const int Red = 0xE74C3C;
    private const int Gray = 0x95A5A6;
    private const int Yellow = 0xF1C40F;
    private const int Blue = 0x3498DB;

    // ntfy priority: 4 high, 3 normal, 2 low
    private static readonly Dictionary<string, WebhookEventInfo> Table = new()
    {
        ["wake_started"] = new("▲", "⏳", "hourglass_flowing_sand", "Server waking", Green, 3),
        ["server_online"] = new("●", "🟢", "green_circle", "Server online", Green, 3),
        ["wake_failed"] = new("✗", "🔴", "red_circle", "Wake failed", Red, 4),
        ["sleep_soon"] = new("◐", "🌙", "crescent_moon", "Server empty", Gray, 3),
        ["server_sleeping"] = new("○", "💤", "zzz", "Server asleep", Gray, 3),
        ["server_stopped"] = new("■", "⏹️", "stop_button", "Server stopped", Gray, 3),
        ["server_crashed"] = new("✗", "💥", "boom", "Server crashed", Red, 4),
        ["player_join"] = new("+", "👋", "wave", "Player joined", Green, 2),
        ["player_leave"] = new("-", "🚪", "door", "Player left", Gray, 2),
        ["player_first_join"] = new("★", "🎉", "tada", "Player joined", Green, 2),
        ["server_empty"] = new("○", "🫥", "dotted_line_face", "Server empty", Gray, 3),
        ["server_full"] = new("■", "🈵", "u6e80", "Server full", Yellow, 3),
        ["uptime_started"] = new("●", "📅", "date", "Scheduled uptime", Green, 3),
        ["downtime_soon"] = new("⚠", "⚠️", "warning", "Downtime soon", Yellow, 3),
        ["downtime_started"] = new("■", "🔒", "lock", "Scheduled downtime", Gray, 3),
        ["wake_denied_schedule"] = new("✗", "🚫", "no_entry_sign", "Wake denied", Yellow, 3),
        ["wake_denied_list"] = new("✗", "🚫", "no_entry_sign", "Wake denied", Yellow, 3),
        ["wake_suspended"] = new("⏸", "⏸️", "pause_button", "Wake suspended", Yellow, 3),
        ["wake_resumed"] = new("▶", "▶️", "arrow_forward", "Wake resumed", Green, 3),
        ["hostname_blocked"] = new("⚠", "🛡️", "shield", "Host blocked", Yellow, 3),
        ["ip_rate_limited"] = new("⚠", "🛡️", "shield", "Rate limited", Yellow, 3),
        ["ip_changed"] = new("↻", "🌐", "globe_with_meridians", "IP changed", Blue, 3),
        ["dyndns_failed"] = new("✗", "🌐", "globe_with_meridians", "DuckDNS failed", Red, 3),
        ["update_available"] = new("↑", "📦", "package", "Update available", Blue, 3),
        ["update_failed"] = new("✗", "📦", "package", "Update failed", Red, 3),
        ["update_rolled_back"] = new("✗", "📦", "package", "Update rolled back", Red, 3),
        ["updated"] = new("✓", "✅", "white_check_mark", "McWOD updated", Blue, 3),
        ["backup_failed"] = new("✗", "💾", "floppy_disk", "Backup failed", Red, 4),
        ["backup_done"] = new("✓", "💾", "floppy_disk", "Backup done", Green, 2),
        ["change_done"] = new("✓", "🛠️", "hammer_and_wrench", "Change done", Green, 2),
        ["change_failed"] = new("✗", "🛠️", "hammer_and_wrench", "Change failed", Red, 4),
        ["disk_low"] = new("⚠", "💽", "minidisc", "Disk low", Yellow, 3),
        ["mcwod_started"] = new("▶", "▶️", "arrow_forward", "McWOD started", Blue, 3),
        ["mcwod_stopped"] = new("■", "⏹️", "stop_button", "McWOD stopped", Blue, 3),
    };

    /// <summary>
    /// Gets the names of all known events.
    /// </summary>
    public static IReadOnlyCollection<string> EventNames => Table.Keys;

    /// <summary>
    /// Returns the optional message parts the target shows, taken from its field list.
    /// </summary>
    /// <param name="hook">The webhook target.</param>
    /// <returns>
    /// A new set of the fields, the default ones when the config list is empty.
    /// </returns>
    public static HashSet<string> FieldsOf(WebhookConfig hook) => new(hook.Fields.Count == 0 ? DefaultFields : hook.Fields, StringComparer.Ordinal);

    /// <summary>
    /// Returns the field list to write into the config for the parts that are switched on.
    /// </summary>
    /// <param name="fields">The message parts that are switched on.</param>
    /// <returns>
    /// An empty list when the fields are the default set; otherwise, the enabled fields in order.
    /// </returns>
    public static List<string> FieldsToList(ISet<string> fields) => fields.SetEquals(DefaultFields) ? [] : [.. AllFields.Where(fields.Contains)];

    /// <summary>
    /// Returns whether the name belongs to a known event.
    /// </summary>
    /// <param name="name">The name of the event.</param>
    /// <returns>
    /// True when the event name is known; otherwise, false.
    /// </returns>
    public static bool IsEvent(string name) => Table.ContainsKey(name);

    /// <summary>
    /// Message with the optional parts the fields allow.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <param name="f">The message parts that are enabled.</param>
    /// <returns>
    /// The plain message without a symbol.
    /// </returns>
    public static string Message(WebhookEvent e, ISet<string> f)
    {
        var who = f.Contains("who");
        var dur = f.Contains("duration") && e.Duration is not null ? Duration(e.Duration.Value) : null;
        var ip = f.Contains("ip") && e.Ip is not null;
        var count = f.Contains("players") && e.Online is not null ? Count(e) : null;
        var until = f.Contains("time") ? e.Until : null;
        var player = e.Player ?? "Someone";
        return e.Name switch
        {
            "wake_started" => "Server WakeUp" + (who && e.Who is not null ? $", by {e.Who}" : null),
            "server_online" => "Server online" + (dur is not null ? $" after {dur}" : null) + (who && e.Who is not null ? $" by {e.Who}" : null),
            "wake_failed" => "ERROR: " + (e.Reason is null or "PC did not respond" ? "PC not responding" : e.Reason)
                + (dur is not null ? $" after {dur}" : null) + (f.Contains("retry") && e.Retry is not null ? $", retry in {Retry(e.Retry.Value)}" : null),
            "sleep_soon" => "Server empty" + (dur is not null ? $", sleeping in {(int)e.Duration!.Value.TotalMinutes} min" : null),
            "server_sleeping" => "Server asleep" + (dur is not null ? $" after {dur} uptime" : null),
            "server_stopped" => "Server stopped" + (who && e.Who is not null ? $" by {e.Who}" : null) + (dur is not null ? $" after {dur}" : null),
            "server_crashed" => "Server crashed" + (dur is not null ? $" after {dur} of uptime" : null),
            "player_join" => $"{e.Player} joined" + (count is not null ? $" ({count} online)" : null),
            "player_leave" => $"{e.Player} left" + (dur is not null ? $" after {dur}" : null) + (count is not null ? $" ({count} online)" : null),
            "player_first_join" => $"{e.Player} joined for the first time",
            "server_empty" => "Last player left, server is void",
            "server_full" => "Server full" + (f.Contains("players") && e.Max > 0 ? $" ({e.Max}/{e.Max})" : null),
            "uptime_started" => "Scheduled uptime" + (until is not null ? $" (on until {until})" : null),
            "downtime_soon" => "Scheduled downtime in 3 min" + (until is not null ? $" ({until})" : null),
            "downtime_started" => "Scheduled downtime" + (until is not null ? $" until {until}" : null),
            "wake_denied_schedule" => $"{(who ? player : "Someone")} tried to join during downtime" + (until is not null ? $" (back at {until})" : null),
            "wake_denied_list" => "Wake denied" + (who ? $" for {player} ({(e.Reason == WebhookEvent.BlacklistReason ? "Wake blacklist" : "Wakelist")})" : null) + (ip ? $" (from {e.Ip})" : null),
            "wake_suspended" => "Wake suspended" + (until is not null ? $" until {until}" : null),
            "wake_resumed" => "Wake resumed",
            "hostname_blocked" => $"Blocked connection to unknown host {e.Host}" + (ip ? $" (from {e.Ip})" : null),
            "ip_rate_limited" => "Too many connections" + (ip ? $" from {e.Ip}" : null) + (f.Contains("time") ? " (blocked for 1 min)" : null),
            "ip_changed" => "Public IP change" + (ip ? $" to {e.Ip}" : null),
            "dyndns_failed" => "DuckDNS failed" + (f.Contains("reason") && e.Reason is not null ? $": {e.Reason}" : null),
            "update_available" => $"Update v{e.Version} available" + (f.Contains("version") && e.CurrentVersion is not null ? $" (current: {e.CurrentVersion})" : null),
            "updated" => $"McWOD updated to v{e.Version}",
            "update_failed" => $"Update to v{e.Version} failed" + (f.Contains("reason") && !string.IsNullOrEmpty(e.Reason) ? $": {e.Reason}" : null),
            "update_rolled_back" => $"Update to v{e.Version} rolled back, the old version runs again" + (f.Contains("reason") && !string.IsNullOrEmpty(e.Reason) ? $": {e.Reason}" : null),
            "backup_failed" => "Backup failed" + (f.Contains("reason") && e.Reason is not null ? $": {e.Reason}" : null),
            "backup_done" => "Backup done",
            "change_done" => e.Reason ?? "Change done",
            "change_failed" => "Change failed" + (f.Contains("reason") && e.Reason is not null ? $": {e.Reason}" : null),
            "disk_low" => "Disk low" + (f.Contains("reason") && e.Reason is not null ? $": {e.Reason}" : null),
            "mcwod_started" => "McWOD" + (f.Contains("version") && e.Version is not null ? $" v{e.Version}" : null) + " started",
            "mcwod_stopped" => "McWOD stopped",
            _ => e.Name,
        };
    }

    /// <summary>
    /// Returns the message with the symbol of its style in front.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <param name="f">The message parts that are enabled.</param>
    /// <param name="style">The symbol style, one of text, unicode or emoji.</param>
    /// <returns>
    /// The message in the given style.
    /// </returns>
    public static string Styled(WebhookEvent e, ISet<string> f, string style)
    {
        var m = Message(e, f);
        return style switch
        {
            "unicode" => $"{Table[e.Name].Unicode} {m}",
            "emoji" => $"{Table[e.Name].Emoji} {m}",
            _ => m,
        };
    }

    /// <summary>
    /// Unicode symbol, for the dashboard and log.
    /// </summary>
    /// <param name="name">The name of the event.</param>
    /// <returns>
    /// A single symbol such as ▲.
    /// </returns>
    public static string Symbol(string name) => Table.TryGetValue(name, out var i) ? i.Unicode : "·";

    /// <summary>
    /// Returns the short title ntfy shows for the event.
    /// </summary>
    /// <param name="name">The name of the event.</param>
    /// <returns>
    /// The ASCII title.
    /// </returns>
    public static string Title(string name) => Table[name].Title;

    /// <summary>
    /// Returns the ntfy tag, an emoji shortcode, of the event.
    /// </summary>
    /// <param name="name">The name of the event.</param>
    /// <returns>
    /// The ntfy shortcode.
    /// </returns>
    public static string Tag(string name) => Table[name].Tag;

    /// <summary>
    /// Returns the color of the Discord embed bar for the event.
    /// </summary>
    /// <param name="name">The name of the event.</param>
    /// <returns>
    /// The color as an RGB integer.
    /// </returns>
    public static int Color(string name) => Table[name].Color;

    /// <summary>
    /// Returns the ntfy priority of the event, from 2 (low) to 4 (high).
    /// </summary>
    /// <param name="name">The name of the event.</param>
    /// <returns>
    /// The ntfy priority.
    /// </returns>
    public static int Priority(string name) => Table[name].Priority;

    // 60s, 5m, 2h 14m
    private static string Duration(TimeSpan t) => t.TotalHours >= 1
        ? string.Create(CultureInfo.InvariantCulture, $"{(int)t.TotalHours}h {t.Minutes}m")
        : t.TotalMinutes >= 2 ? string.Create(CultureInfo.InvariantCulture, $"{(int)t.TotalMinutes}m") : string.Create(CultureInfo.InvariantCulture, $"{(int)t.TotalSeconds}s");

    private static string Retry(TimeSpan t) => t.TotalSeconds >= 60
        ? string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Ceiling(t.TotalMinutes)} min")
        : string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Ceiling(t.TotalSeconds)}s");

    private static string Count(WebhookEvent e) => e.Max > 0 ? $"{e.Online}/{e.Max}" : $"{e.Online}";
}
