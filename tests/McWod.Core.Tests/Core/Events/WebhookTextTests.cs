using McWod.Core.Events;

namespace McWod.Core.Tests.Events;

public sealed class WebhookTextTests
{
    private static readonly ISet<string> All = new HashSet<string>(WebhookText.AllFields);
    private static readonly ISet<string> None = new HashSet<string>();

    public static TheoryData<WebhookEvent, string, string> Cases() => new()
    {
        { E("wake_started", who: "Gtime"), "Server WakeUp, by Gtime", "Server WakeUp" },
        { E("server_online", who: "Gtime", dur: 41), "Server online after 41s by Gtime", "Server online" },
        { E("wake_failed", dur: 60, retry: 120), "ERROR: PC not responding after 60s, retry in 2 min", "ERROR: PC not responding" },
        { E("wake_failed", reason: "Minecraft not ready"), "ERROR: Minecraft not ready", "ERROR: Minecraft not ready" },
        { E("sleep_soon", dur: 900), "Server empty, sleeping in 15 min", "Server empty" },
        { E("server_sleeping", dur: 8040), "Server asleep after 2h 14m uptime", "Server asleep" },
        { E("server_stopped", who: "schedule", dur: 8040), "Server stopped by schedule after 2h 14m", "Server stopped" },
        { E("server_crashed", dur: 3780), "Server crashed after 1h 3m of uptime", "Server crashed" },
        { E("player_join", player: "Gtime", online: 3, max: 10), "Gtime joined (3/10 online)", "Gtime joined" },
        { E("player_leave", player: "Gtime", dur: 4320, online: 2, max: 10), "Gtime left after 1h 12m (2/10 online)", "Gtime left" },
        { E("player_first_join", player: "Gtime"), "Gtime joined for the first time", "Gtime joined for the first time" },
        { E("server_empty"), "Last player left, server is void", "Last player left, server is void" },
        { E("server_full", max: 10), "Server full (10/10)", "Server full" },
        { E("uptime_started", until: "23:00"), "Scheduled uptime (on until 23:00)", "Scheduled uptime" },
        { E("downtime_soon", until: "23:00"), "Scheduled downtime in 3 min (23:00)", "Scheduled downtime in 3 min" },
        { E("downtime_started", until: "18:00"), "Scheduled downtime until 18:00", "Scheduled downtime" },
        { E("wake_denied_schedule", player: "Gtime", until: "18:00"), "Gtime tried to join during downtime (back at 18:00)", "Someone tried to join during downtime" },
        { E("wake_denied_list", player: "Paluten", ip: "1.2.3.4"), "Wake denied for Paluten (Wakelist) (from 1.2.3.4)", "Wake denied" },
        { new WebhookEvent { Name = "wake_denied_list", Time = DateTimeOffset.UnixEpoch, Player = "Zombey", Reason = WebhookEvent.BlacklistReason }, "Wake denied for Zombey (Wake blacklist)", "Wake denied" },
        { E("wake_suspended", until: "18:30"), "Wake suspended until 18:30", "Wake suspended" },
        { E("wake_resumed"), "Wake resumed", "Wake resumed" },
        { E("hostname_blocked", host: "scan.example", ip: "1.2.3.4"), "Blocked connection to unknown host scan.example (from 1.2.3.4)", "Blocked connection to unknown host scan.example" },
        { E("ip_rate_limited", ip: "1.2.3.4"), "Too many connections from 1.2.3.4 (blocked for 1 min)", "Too many connections" },
        { E("ip_changed", ip: "1.2.3.4"), "Public IP change to 1.2.3.4", "Public IP change" },
        { E("dyndns_failed", reason: "invalid token"), "DuckDNS failed: invalid token", "DuckDNS failed" },
        { E("update_available", version: "1.1.0", current: "1.0.0"), "Update v1.1.0 available (current: 1.0.0)", "Update v1.1.0 available" },
        { E("updated", version: "1.1.0"), "McWOD updated to v1.1.0", "McWOD updated to v1.1.0" },
        { E("update_failed", version: "1.2.0", reason: "checksum"), "Update to v1.2.0 failed: checksum", "Update to v1.2.0 failed" },
        { E("update_rolled_back", version: "1.2.0", reason: "did not start"), "Update to v1.2.0 rolled back, the old version runs again: did not start", "Update to v1.2.0 rolled back, the old version runs again" },
        { E("backup_failed", reason: "no new backup for 20h"), "Backup failed: no new backup for 20h", "Backup failed" },
        { E("backup_done"), "Backup done", "Backup done" },
        { E("change_done", reason: "Version set to 1.21.4"), "Version set to 1.21.4", "Version set to 1.21.4" },
        { E("change_failed", reason: "version 9.9 not changed: boom"), "Change failed: version 9.9 not changed: boom", "Change failed" },
        { E("disk_low", reason: "data 3G free of 500G"), "Disk low: data 3G free of 500G", "Disk low" },
        { E("mcwod_started", version: "1.0.0"), "McWOD v1.0.0 started", "McWOD started" },
        { E("mcwod_stopped"), "McWOD stopped", "McWOD stopped" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void FieldsOnAndOff(WebhookEvent e, string on, string off)
    {
        Assert.Equal(on, WebhookText.Message(e, All));
        Assert.Equal(off, WebhookText.Message(e, None));
    }

    [Fact]
    public void EveryEventHasATextCase()
    {
        var covered = Cases().Select(c => ((WebhookEvent)c[0]!).Name).ToHashSet();
        Assert.Empty(WebhookText.EventNames.Except(covered));
    }

    [Fact]
    public void StyleSymbols()
    {
        var e = E("server_online", dur: 41);
        Assert.Equal("Server online after 41s", WebhookText.Styled(e, All, "text"));
        Assert.Equal("● Server online after 41s", WebhookText.Styled(e, All, "unicode"));
        Assert.Equal("🟢 Server online after 41s", WebhookText.Styled(e, All, "emoji"));
    }

    private static WebhookEvent E(
        string name,
        string? player = null,
        string? who = null,
        int? dur = null,
        int? online = null,
        int? max = null,
        string? until = null,
        int? retry = null,
        string? reason = null,
        string? version = null,
        string? current = null,
        string? ip = null,
        string? host = null) => new()
        {
            Name = name,
            Player = player,
            Who = who,
            Duration = dur is { } d ? TimeSpan.FromSeconds(d) : null,
            Online = online,
            Max = max,
            Until = until,
            Retry = retry is { } r ? TimeSpan.FromSeconds(r) : null,
            Reason = reason,
            Version = version,
            CurrentVersion = current,
            Ip = ip,
            Host = host,
        };
}
