using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Notify.Webhook;

namespace McWod.Core.Tests.Notify.Webhook;

public sealed class WebhookPayloadTests
{
    private static readonly DateTimeOffset T = new(2026, 11, 19, 18, 2, 41, TimeSpan.Zero);

    [Fact]
    public void DiscordBytesStayTheSame()
    {
        var e = new WebhookEvent { Name = "player_join", Time = T, Player = "<Notch>&é" };
        Assert.Equal("{\"allowed_mentions\":{\"parse\":[]},\"embeds\":[{\"title\":\"\\u003CNotch\\u003E\\u0026\\u00E9 joined\",\"color\":3066993,\"timestamp\":\"2026-11-19T18:02:41Z\",\"footer\":{\"text\":\"McWOD\"}}]}", Body(new WebhookConfig { Format = "discord", Style = "text" }, e));
    }

    [Fact]
    public void JsonBytesStayTheSame()
    {
        var e = new WebhookEvent { Name = "server_online", Time = T, Player = "Notch", Host = "h.example.test", Who = "Gronkh", Duration = TimeSpan.FromSeconds(61.9), Online = 2, Max = 20, Until = "22:00", Retry = TimeSpan.FromSeconds(1.2), Reason = "r\"q", Version = "1.2", CurrentVersion = "1.1", Ip = "192.0.2.1" };
        var all = new WebhookConfig { Format = "json", Fields = ["who", "duration", "players", "time", "retry", "reason", "version", "ip"] };
        Assert.Equal("{\"event\":\"server_online\",\"time\":\"2026-11-19T18:02:41Z\",\"player\":\"Notch\",\"host\":\"h.example.test\",\"woken_by\":\"Gronkh\",\"boot_seconds\":61,\"players_online\":2,\"players_max\":20,\"until\":\"22:00\",\"retry_seconds\":2,\"reason\":\"r\\u0022q\",\"version\":\"1.2\",\"current_version\":\"1.1\",\"ip\":\"192.0.2.1\",\"message\":\"Server online after 61s by Gronkh\"}", Body(all, e));
        Assert.Equal("{\"event\":\"server_stopped\",\"time\":\"2026-11-19T18:02:41Z\",\"stopped_by\":\"schedule\",\"uptime_seconds\":5,\"players_online\":0,\"message\":\"Server stopped by schedule after 5s\"}", Body(all, new WebhookEvent { Name = "server_stopped", Time = T, Who = "schedule", Duration = TimeSpan.FromSeconds(5), Online = 0, Max = 0 }));
        Assert.Equal("{\"event\":\"sleep_soon\",\"time\":\"2026-11-19T18:02:41Z\",\"sleep_in_seconds\":60,\"message\":\"Server empty, sleeping in 1 min\"}", Body(all, new WebhookEvent { Name = "sleep_soon", Time = T, Duration = TimeSpan.FromMinutes(1) }));
        Assert.Equal("{\"event\":\"server_online\",\"time\":\"2026-11-19T18:02:41Z\",\"player\":\"Notch\",\"host\":\"h.example.test\",\"players_online\":2,\"players_max\":20,\"message\":\"Server online\"}", Body(new WebhookConfig { Format = "json", Fields = ["players"] }, e));
    }

    private static string Body(WebhookConfig cfg, WebhookEvent e)
    {
        using var req = WebhookPayload.Build(cfg, WebhookText.FieldsOf(cfg), e);
        return req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
    }
}
