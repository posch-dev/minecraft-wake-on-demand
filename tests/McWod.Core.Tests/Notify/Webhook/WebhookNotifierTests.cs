using System.Text.Json;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Core.Tests;
using McWod.Notify.Webhook;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Notify.Webhook;

public sealed class WebhookNotifierTests
{
    private const string Secret = "https://hooks.example.test/api/webhooks/SECRET-ID";
    private static readonly DateTimeOffset T = new(2026, 11, 19, 18, 2, 41, TimeSpan.Zero);

    private readonly ListLogger<WebhookNotifier> _log = new();
    private readonly FakeTimeProvider _time = new();
    private readonly List<(HttpRequestMessage Req, string Body)> _sent = [];
    private Func<HttpResponseMessage> _reply = () => new HttpResponseMessage(System.Net.HttpStatusCode.NoContent);

    [Fact]
    public async Task DiscordEmbed()
    {
        await Run(new WebhookConfig { Url = Secret, Format = "discord", Style = "emoji" }, E("server_online"));
        var doc = JsonDocument.Parse(_sent.Single().Body).RootElement;
        var embed = doc.GetProperty("embeds")[0];
        Assert.Equal("🟢 Server online", embed.GetProperty("title").GetString());
        Assert.Equal(0x2ECC71, embed.GetProperty("color").GetInt32());
        Assert.Equal("McWOD", embed.GetProperty("footer").GetProperty("text").GetString());
        Assert.Equal("2026-11-19T18:02:41Z", embed.GetProperty("timestamp").GetString());
        Assert.Empty(doc.GetProperty("allowed_mentions").GetProperty("parse").EnumerateArray());
    }

    [Fact]
    public async Task NtfyTitleBodyTagPriorityToken()
    {
        await Run(new WebhookConfig { Url = Secret, Format = "ntfy", Style = "emoji", Token = "tk_secret" }, E("server_crashed", dur: 60));
        var (req, body) = _sent.Single();
        Assert.Equal("Server crashed after 60s of uptime", body);
        Assert.Equal("Server crashed", req.Headers.GetValues("Title").Single());
        Assert.Equal("boom", req.Headers.GetValues("Tags").Single());
        Assert.Equal("4", req.Headers.GetValues("Priority").Single());
        Assert.Equal("Bearer tk_secret", req.Headers.Authorization!.ToString());
    }

    [Fact]
    public async Task NtfyUnicodeStyleNoTag()
    {
        await Run(new WebhookConfig { Url = Secret, Format = "ntfy", Style = "unicode" }, E("player_join", player: "Rotpilz", online: 1));
        var (req, body) = _sent.Single();
        Assert.Equal("+ Rotpilz joined (1 online)", body);
        Assert.False(req.Headers.Contains("Tags"));
        Assert.Equal("2", req.Headers.GetValues("Priority").Single());
    }

    [Fact]
    public async Task JsonHasEventTimeEnabledFieldsAndMessage()
    {
        var hook = new WebhookConfig { Url = Secret, Format = "json", Style = "emoji", Fields = ["who", "duration"] };
        await Run(hook, E("server_online", who: "Rotpilz", dur: 41, online: 3));
        var doc = JsonDocument.Parse(_sent.Single().Body).RootElement;
        Assert.Equal("server_online", doc.GetProperty("event").GetString());
        Assert.Equal("2026-11-19T18:02:41Z", doc.GetProperty("time").GetString());
        Assert.Equal(41, doc.GetProperty("boot_seconds").GetInt32());
        Assert.Equal("Rotpilz", doc.GetProperty("woken_by").GetString());
        Assert.False(doc.TryGetProperty("players_online", out _));
        Assert.Equal("Server online after 41s by Rotpilz", doc.GetProperty("message").GetString());
    }

    [Fact]
    public async Task EventAndPlayerFilters()
    {
        var hook = new WebhookConfig { Url = Secret, Format = "json", Events = ["player_join", "server_online"], Players = ["rotpilz"] };
        await Run(hook, E("player_join", player: "Rotpilz"), E("player_join", player: "LPmitKev"), E("player_leave", player: "Rotpilz"), E("server_online"), E("server_empty"));
        Assert.Equal(["player_join", "server_online"], _sent.Select(s => JsonDocument.Parse(s.Body).RootElement.GetProperty("event").GetString()));
    }

    [Fact]
    public async Task BackupDoneOnlyForTargetsThatListIt()
    {
        await Run(new WebhookConfig { Url = Secret, Format = "json" }, E("backup_done"), E("backup_failed"));
        Assert.Equal(["backup_failed"], _sent.Select(s => JsonDocument.Parse(s.Body).RootElement.GetProperty("event").GetString()));
        _sent.Clear();
        await Run(new WebhookConfig { Url = Secret, Format = "json", Events = ["backup_done"] }, E("backup_done"), E("backup_failed"));
        Assert.Equal(["backup_done"], _sent.Select(s => JsonDocument.Parse(s.Body).RootElement.GetProperty("event").GetString()));
    }

    [Fact]
    public async Task SecurityOncePerIpPerHour()
    {
        var hook = new WebhookConfig { Url = Secret, Format = "json" };
        var n = new WebhookNotifier([hook], new HttpClient(new WebhookNotifierStub(_sent, () => _reply())), _time, _log);
        n.Notify(E("ip_rate_limited", ip: "1.2.3.4"));
        n.Notify(E("ip_rate_limited", ip: "1.2.3.4"));
        n.Notify(E("hostname_blocked", ip: "1.2.3.4", host: "x"));
        n.Notify(E("ip_rate_limited", ip: "5.6.7.8"));
        _time.Advance(TimeSpan.FromMinutes(61));
        n.Notify(E("ip_rate_limited", ip: "1.2.3.4"));
        n.Complete();
        await n.RunAsync(CancellationToken.None);
        Assert.Equal(4, _sent.Count);
    }

    [Fact]
    public async Task UpdateSwapsTargetsAndSkipsDisabled()
    {
        var n = new WebhookNotifier([new WebhookConfig { Url = Secret, Format = "json" }], new HttpClient(new WebhookNotifierStub(_sent, () => _reply())), _time, _log);
        Assert.True(n.Any);
        n.Update([new WebhookConfig { Url = Secret, Format = "json", Enabled = false }]);
        Assert.False(n.Any);
        n.Update([new WebhookConfig { Url = "https://other.example.test/x", Format = "json" }]);
        n.Notify(E("mcwod_started"));
        n.Complete();
        await n.RunAsync(CancellationToken.None);
        Assert.Equal("other.example.test", _sent.Single().Req.RequestUri!.Host);
    }

    [Fact]
    public async Task TestSendsOneMessageAndReportsTheReasonWithoutUrl()
    {
        var hook = new WebhookConfig { Url = Secret, Format = "json" };
        using var http = new HttpClient(new WebhookNotifierStub(_sent, () => _reply()));
        Assert.Null(await WebhookNotifier.TestAsync(http, hook, "1.0.0", CancellationToken.None));
        Assert.Equal("McWOD started", JsonDocument.Parse(_sent.Single().Body).RootElement.GetProperty("message").GetString());

        _reply = () => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
        Assert.Equal("HTTP 404", await WebhookNotifier.TestAsync(http, hook, "1.0.0", CancellationToken.None));
        _reply = () => throw new HttpRequestException("boom " + Secret);
        Assert.DoesNotContain("SECRET", await WebhookNotifier.TestAsync(http, hook, "1.0.0", CancellationToken.None) ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void RaisedWithoutTargetsAfterSpamFilter()
    {
        var n = new WebhookNotifier([], new HttpClient(new WebhookNotifierStub(_sent, () => _reply())), _time, _log);
        var got = new List<string>();
        n.Raised += (_, e) => got.Add(e.Name);
        n.Notify(E("player_join"));
        n.Notify(E("ip_rate_limited", ip: "1.2.3.4"));
        n.Notify(E("ip_rate_limited", ip: "1.2.3.4"));
        Assert.Equal(["player_join", "ip_rate_limited"], got);
    }

    [Fact]
    public async Task LogOnlyEventsNeverPostAndSendsGoToTheLog()
    {
        var n = new WebhookNotifier([new WebhookConfig { Url = Secret, Format = "json" }], new HttpClient(new WebhookNotifierStub(_sent, () => _reply())), _time, _log);
        var got = new List<string>();
        n.Raised += (_, e) => got.Add($"{e.Name} {e.Host} {e.Reason}".Trim());
        n.Notify(E("ssh_command"));
        n.Notify(E("server_online"));
        n.Complete();
        await n.RunAsync(CancellationToken.None);
        Assert.Single(_sent);
        Assert.Equal(["ssh_command", "server_online", "webhook_sent hooks.example.test server_online"], got);
    }

    [Fact]
    public async Task FailuresAreLoggedWithHostOnly()
    {
        _reply = () => new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden);
        await Run(new WebhookConfig { Url = Secret, Format = "json" }, E("mcwod_started"));
        var (_, msg) = Assert.Single(_log.Entries);
        Assert.Contains("hooks.example.test", msg, StringComparison.Ordinal);
        Assert.Contains("403", msg, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", msg, StringComparison.Ordinal);

        _reply = () => throw new HttpRequestException("boom " + Secret);
        await Run(new WebhookConfig { Url = Secret, Format = "json" }, E("mcwod_started"));
        Assert.DoesNotContain(_log.Entries, e => e.Message.Contains("SECRET", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OneBrokenTargetDoesNotStopTheNext()
    {
        var hooks = new[] { new WebhookConfig { Url = "https://bad.example.test/x", Format = "json" }, new WebhookConfig { Url = Secret, Format = "json" } };
        var n = new WebhookNotifier(hooks, new HttpClient(new WebhookNotifierStub(_sent, () => _reply(), r => r.RequestUri!.Host == "bad.example.test")), _time, _log);
        n.Notify(E("mcwod_started"));
        n.Complete();
        await n.RunAsync(CancellationToken.None);
        Assert.Equal(2, _sent.Count);
        Assert.Single(_log.Entries);
    }

    private static WebhookEvent E(
        string name,
        string? player = null,
        string? who = null,
        int? dur = null,
        int? online = null,
        string? ip = null,
        string? host = null) => new()
    {
        Name = name,
        Time = T,
        Player = player,
        Who = who,
        Duration = dur is { } d ? TimeSpan.FromSeconds(d) : null,
        Online = online,
        Ip = ip,
        Host = host,
    };

    private async Task Run(WebhookConfig hook, params WebhookEvent[] events)
    {
        var n = new WebhookNotifier([hook], new HttpClient(new WebhookNotifierStub(_sent, () => _reply())), _time, _log);
        foreach (var e in events)
        {
            n.Notify(e);
        }

        n.Complete();
        await n.RunAsync(CancellationToken.None);
    }
}
