using System.Text.Json;
using McWod.App.Webhook;
using McWod.Core.Config;
using McWod.Core.Tests;
using McWod.Core.Tests.Notify.Webhook;
using McWod.Core.Tests.Power.Server;
using McWod.Minecraft.Server;
using McWod.Notify.Webhook;
using McWod.Power.Server;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.App.Webhook;

public sealed class WebhookHooksTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-hooks").FullName;
    private readonly FakeNet _net = new() { Status = new ServerVersion("1.21.4", 769) };
    private readonly FakeBackend _backend = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 19, 12, 0, 0, TimeSpan.Zero));
    private readonly ServerConfig _cfg = new() { Motd = new MotdConfig { MaxPlayers = 10 } };
    private readonly List<string> _sent = [];
    private readonly ServerInstance _server;
    private readonly PlayerTracker _tracker;
    private readonly WebhookNotifier _notifier;
    private string _reply = string.Empty;

    public WebhookHooksTests()
    {
        _server = new ServerInstance(_cfg, _backend, _net, _time, new ListLogger<ServerInstance>());
        _backend.OnRcon = () => _reply;
        _tracker = new PlayerTracker(_server, _backend, _time, new ListLogger<PlayerTracker>());
        var hook = new WebhookConfig { Url = "https://hooks.example.test/x", Format = "json" };
        _notifier = new WebhookNotifier([hook], new HttpClient(new WebhookHooksStub(_sent)), _time, new ListLogger<WebhookNotifier>());
    }

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task JoinFirstJoinLeaveWithCountsAndPlayTime()
    {
        var known = Path.Combine(_dir, "known");
        await File.WriteAllTextAsync(known, "DanTDM\n");
        _ = new WebhookHooks(_notifier, _server, _tracker, _time, new ListLogger<WebhookHooks>(), known);
        await _server.RefreshAsync();
        await Poll("There are 2 of a max of 10 players online: Earliboy, dantdm");
        _time.Advance(TimeSpan.FromMinutes(72));
        await Poll("There are 1 of a max of 10 players online: dantdm");
        var all = await Sent();
        Assert.Equal(["player_first_join:Earliboy:2", "player_join:dantdm:2", "player_leave:Earliboy:1"], all.Where(e => e.StartsWith("player", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.Contains("Earliboy", await File.ReadAllTextAsync(known), StringComparison.Ordinal);
        Assert.Contains(_sent, b => b.Contains("Earliboy left after 1h 12m (1/10 online)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EmptyOnlyAfterPlayersSleepSoonAlways()
    {
        _ = new WebhookHooks(_notifier, _server, _tracker, _time, new ListLogger<WebhookHooks>());
        await _server.RefreshAsync();
        await Poll("There are 0 of a max of 10 players online:");
        await Poll("There are 1 of a max of 10 players online: Earliboy");
        await Poll("There are 0 of a max of 10 players online:");
        Assert.Equal(["sleep_soon", "player_first_join", "player_leave", "server_empty", "sleep_soon"], (await Sent()).Select(e => e.Split(':')[0]));
        Assert.Contains(_sent, b => b.Contains("Server empty, sleeping in 10 min", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ServerFullHasCount()
    {
        _cfg.Motd.MaxPlayers = 1;

        // tracker reads max when made
        var tracker = new PlayerTracker(_server, _backend, _time, new ListLogger<PlayerTracker>());
        _ = new WebhookHooks(_notifier, _server, tracker, _time, new ListLogger<WebhookHooks>());
        await _server.RefreshAsync();
        _reply = "There are 1 of a max of 1 players online: Earliboy";
        await tracker.PollAsync(default);
        await Sent();
        Assert.Contains(_sent, b => b.Contains("Server full (1/1)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ScheduleEventsFireOnceAtTheEdges()
    {
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "off", From = "23:00", To = "06:00" });
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "on", From = "18:00", To = "22:00" });
        var h = new WebhookHooks(_notifier, _server, _tracker, _time, new ListLogger<WebhookHooks>());
        h.PollSchedule(); // 12:00, learns only
        At(18, 0);
        h.PollSchedule();
        h.PollSchedule();
        At(22, 58);
        h.PollSchedule();
        h.PollSchedule();
        At(23, 0);
        h.PollSchedule();
        At(23, 30);
        h.PollSchedule();
        Assert.Equal(["uptime_started", "downtime_soon", "downtime_started"], (await Sent()).Select(e => e.Split(':')[0]));
        Assert.Contains(_sent, b => b.Contains("Scheduled uptime (on until 22:00)", StringComparison.Ordinal));
        Assert.Contains(_sent, b => b.Contains("Scheduled downtime in 3 min (23:00)", StringComparison.Ordinal));
        Assert.Contains(_sent, b => b.Contains("Scheduled downtime until 06:00", StringComparison.Ordinal));
    }

    [Fact]
    public async Task StartingInsideAWindowSaysNothing()
    {
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "off", From = "10:00", To = "14:00" });
        new WebhookHooks(_notifier, _server, _tracker, _time, new ListLogger<WebhookHooks>()).PollSchedule();
        Assert.Empty(await Sent());
    }

    private void At(int h, int m) => _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, h, m, 0, TimeSpan.Zero));

    private Task Poll(string reply)
    {
        _reply = reply;
        return _tracker.PollAsync(default);
    }

    // "event:player:online" per sent body, in send order
    private async Task<List<string>> Sent()
    {
        _notifier.Complete();
        await _notifier.RunAsync(CancellationToken.None);
        return _sent.Select(b =>
        {
            var d = JsonDocument.Parse(b).RootElement;
            return $"{d.GetProperty("event").GetString()}:{(d.TryGetProperty("player", out var p) ? p.GetString() : null)}:{(d.TryGetProperty("players_online", out var n) ? n.GetInt32() : 0)}";
        }).ToList();
    }
}
