using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Core.Tests.Gate.Proxy;

/// <summary>what is dropped before any answer: garbage, hostnames, rate limit, webhooks.</summary>
public sealed class ProxyGateTests : ProxyTestBase
{
    [Theory]
    [InlineData(new byte[] { 3, 7, 1, 2 })] // wrong packet id
    [InlineData(new byte[] { 0xFF, 0xFF, 0x7F })] // way too long
    public async Task GarbageClosedSilently(byte[] garbage)
    {
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(garbage);
        await AssertClosed(s);
    }

    [Theory]
    [InlineData("mc.example.org")]
    [InlineData("MC.Example.ORG")]
    [InlineData("mc.example.org.")]
    [InlineData("mc.example.org\0FML3\0")]
    public async Task HostnameOnListAllowed(string host)
    {
        Cfg.Watcher.AllowedHostnames.Add("mc.example.org");
        Cfg.Transfer.LocalNetworks.Add("192.168.1.0/24"); // loopback not local now
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, host, 25565, 1), Packets.StatusRequest()));
        Assert.Contains("asleep", (await ReadStatus(s)).GetRawText(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1.2.3.4", 1)]
    [InlineData("scanner.ip", 2)]
    [InlineData("mc.example.org.evil", 2)]
    public async Task HostnameNotOnListDropped(string host, int next)
    {
        Cfg.Watcher.AllowedHostnames.Add("mc.example.org");
        Cfg.Transfer.LocalNetworks.Add("192.168.1.0/24");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, host, 25565, next), Packets.StatusRequest()));
        await AssertClosed(s);
        Assert.Equal(0, Net.Wols);
    }

    [Theory]
    [InlineData("new.duckdns.org", true)]
    [InlineData("old.duckdns.org", false)]
    public async Task DuckDnsOnlyAcceptsItsCurrentName(string host, bool allowed)
    {
        Cfg.DuckDns = new DuckDnsConfig { Enabled = true, Domain = "new", Token = "t" };
        Cfg.Transfer.LocalNetworks.Add("192.168.1.0/24");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, host, 25565, 1), Packets.StatusRequest()));
        if (allowed)
        {
            Assert.Contains("asleep", (await ReadStatus(s)).GetRawText(), StringComparison.Ordinal);
        }
        else
        {
            await AssertClosed(s);
        }
    }

    [Fact]
    public async Task LocalClientSkipsHostnameFilter()
    {
        Cfg.Watcher.AllowedHostnames.Add("mc.example.org");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "127.0.0.1", 25565, 1), Packets.StatusRequest()));
        Assert.Contains("asleep", (await ReadStatus(s)).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RateLimitDropsOverMax()
    {
        Cfg.Watcher.RateLimit.MaxPerMinute = 2;
        Start();
        for (var i = 0; i < 2; i++)
        {
            using var ok = await Connect();
            await ok.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
            await ReadStatus(ok.GetStream());
        }

        using (var over = await Connect())
        {
            await over.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
            await AssertClosed(over.GetStream());
        }

        Time.Advance(TimeSpan.FromMinutes(1));
        using var again = await Connect();
        await again.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
        await ReadStatus(again.GetStream());
    }

    [Fact]
    public async Task RateLimitOff()
    {
        Cfg.Watcher.RateLimit = new RateLimitConfig { Enabled = false, MaxPerMinute = 1 };
        Start();
        for (var i = 0; i < 3; i++)
        {
            using var c = await Connect();
            await c.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
            await ReadStatus(c.GetStream());
        }
    }

    [Fact]
    public async Task WebhookRateLimitOncePerWindow()
    {
        Watch = true;
        Cfg.Watcher.RateLimit.MaxPerMinute = 1;
        Start();
        for (var i = 0; i < 3; i++)
        {
            using var c = await Connect();
            await c.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
            await (i == 0 ? ReadStatus(c.GetStream()) : AssertClosed(c.GetStream()));
        }

        await Until(() => Notes.Count > 0);
        var n = Assert.Single(Notes);
        Assert.Equal(("ip_rate_limited", "127.0.0.1"), (n.Name, n.Ip));
    }

    [Fact]
    public async Task WebhookHostnameBlocked()
    {
        Watch = true;
        Cfg.Watcher.AllowedHostnames.Add("mc.example.org");
        Cfg.Transfer.LocalNetworks.Add("192.168.1.0/24");
        Start();
        using var c = await Connect();
        await c.GetStream().WriteAsync(Cat(Handshake.Build(767, "scan.example\0FML3\0", 25565, 1), Packets.StatusRequest()));
        await AssertClosed(c.GetStream());
        var n = Assert.Single(Notes);
        Assert.Equal(("hostname_blocked", "scan.example"), (n.Name, n.Host));
    }

    [Fact]
    public async Task WebhookWakeDeniedByList()
    {
        Watch = true;
        Cfg.Servers[0].WakeList.Add("Paluten");
        Start();
        using var c = await Connect();
        await c.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Zombey")));
        await Frame(c.GetStream());
        var n = Assert.Single(Notes);
        Assert.Equal(("wake_denied_list", "Zombey", "127.0.0.1"), (n.Name, n.Player, n.Ip));
        Assert.Equal(WebhookEvent.NotListedReason, n.Reason);
    }

    [Fact]
    public async Task WebhookWakeDeniedByBlacklist()
    {
        Watch = true;
        Cfg.Servers[0].WakeBlacklist.Add("Zombey");
        Start();
        using var c = await Connect();
        await c.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Zombey")));
        await Frame(c.GetStream());
        var n = Assert.Single(Notes);
        Assert.Equal(("wake_denied_list", "Zombey", WebhookEvent.BlacklistReason), (n.Name, n.Player, n.Reason));
    }

    [Fact]
    public async Task WebhookWakeDeniedBySchedule()
    {
        Watch = true;
        Cfg.Servers[0].Schedules.Add(new ScheduleConfig { Mode = "off", From = "10:00", To = "14:00" });
        Time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 12, 0, 0, TimeSpan.Zero));
        Start();
        using var c = await Connect();
        await c.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("GommeHD")));
        await Frame(c.GetStream());
        var n = Assert.Single(Notes);
        Assert.Equal(("wake_denied_schedule", "GommeHD", "14:00"), (n.Name, n.Player, n.Until));
    }

    [Fact]
    public async Task WebhookNameReachesTheWake()
    {
        Watch = true;
        var server = Start();
        var by = new List<string?>();
        server.Notable += (_, e) => by.Add(e.Name + ":" + e.Who);
        using var c = await Connect();
        await c.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("GommeHD")));
        await Frame(c.GetStream());
        await Until(() => by.Contains("wake_started:GommeHD"));
    }
}
