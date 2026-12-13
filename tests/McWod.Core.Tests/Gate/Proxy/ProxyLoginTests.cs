using McWod.Core.Config;
using McWod.Gate.Proxy;
using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Core.Tests.Gate.Proxy;

/// <summary>login while asleep: wake, kick reasons, wake lists.</summary>
public sealed class ProxyLoginTests : ProxyTestBase
{
    [Fact]
    public async Task LoginWhileAsleepWakesAndKicks()
    {
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Handshake.Build(767, "x", 25565, 2));
        var kick = await Frame(s);
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), kick);
        Assert.Equal(0, await s.ReadAsync(new byte[1]));
        await Until(() => Net.Wols == 1);
    }

    [Fact]
    public async Task TransferIntentLogsInLikeLogin()
    {
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 3), LoginStart("Stegi")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s));
        await Until(() => Net.Wols == 1);
    }

    [Fact]
    public async Task KickEndsWithEofEvenWithUnreadBytes()
    {
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        var login = LoginStart("Dner"); // no wake list, stays unread
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), login, new byte[300]));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s));
        Assert.Equal(0, await s.ReadAsync(new byte[16]).AsTask().WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task JoinDuringARestoreIsKickedWithTheReason()
    {
        var server = Start();
        var end = new TaskCompletionSource<string>();
        var restore = server.RestoreAsync(() => end.Task);

        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Notch")));
        Assert.Equal(Packets.LoginDisconnect(Kicker.RestoringText), await Frame(s));
        await AssertClosed(s);
        Assert.Equal(0, Net.Wols);

        end.SetResult("restored");
        await restore;
        using var c2 = await Connect();
        var s2 = c2.GetStream();
        await s2.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Notch")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s2));
    }

    [Fact]
    public async Task SuspendedWakeKicksAndShowsMaintenanceUntilItEnds()
    {
        Cfg.Servers[0].WakeList.Add("Notch");
        var server = Start();
        server.WakeSuspension.Suspend(TimeSpan.FromMinutes(30));
        var text = MotdConfig.DefaultSuspended.Replace("{until}", "00:30", StringComparison.Ordinal);

        // no wake, not even for the wake list; ping shows the same text
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Notch")));
        Assert.Equal(Packets.LoginDisconnect(text), await Frame(s));
        await AssertClosed(s);
        using var p = await Connect();
        var ps = p.GetStream();
        await ps.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
        Assert.Contains("Maintenance until 00:30", (await ReadStatus(ps)).GetRawText(), StringComparison.Ordinal);
        Assert.Equal(0, Net.Wols);

        // over by itself, wake works again
        Time.Advance(TimeSpan.FromMinutes(31));
        using var c2 = await Connect();
        var s2 = c2.GetStream();
        await s2.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Notch")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s2));
    }

    [Fact]
    public async Task VariablesAreFilledInPingAndKick()
    {
        Cfg.Servers[0].Motd.Sleeping = "{\"text\":\"{world} sleeps {nope}\"}";
        Cfg.Servers[0].Motd.LoginWait = "{\"text\":\"{world} wakes up\"}";
        Values["world"] = "\"survival\"";
        Start();

        using var p = await Connect();
        await p.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
        Assert.Equal("\"survival\" sleeps {nope}", (await ReadStatus(p.GetStream())).GetProperty("description").GetProperty("text").GetString());

        using var c = await Connect();
        await c.GetStream().WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Notch")));
        Assert.Equal(Packets.LoginDisconnect("""{"text":"\u0022survival\u0022 wakes up"}"""), await Frame(c.GetStream()));
    }

    [Fact]
    public async Task ResumedWakeWorksAtOnce()
    {
        var server = Start();
        server.WakeSuspension.Suspend(TimeSpan.FromHours(1));
        server.WakeSuspension.Resume();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Gronkh")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s));
    }

    [Fact]
    public async Task ForcedStartBootShowsStartingNotForcedOff()
    {
        Cfg.Servers[0].Schedules.Add(new ScheduleConfig { Mode = "off", From = "10:00", To = "14:00" });
        Time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 12, 0, 0, TimeSpan.Zero));
        using var gate = new ManualResetEventSlim();
        Net.OnWake = gate.Wait;
        var server = Start();
        server.ForceStart();
        _ = server.WakeAsync();
        await Until(() => server.State == ServerState.Waking);

        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Gronkh")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s));

        using var c2 = await Connect();
        var s2 = c2.GetStream();
        await s2.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
        Assert.Contains("McWOD: server starting", (await ReadStatus(s2)).GetRawText(), StringComparison.Ordinal);
        gate.Set();
    }

    [Fact]
    public async Task ForcedOffKicksWithoutWake()
    {
        Cfg.Servers[0].Schedules.Add(new ScheduleConfig { Mode = "off", From = "10:00", To = "14:00" });
        Time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 12, 0, 0, TimeSpan.Zero));
        Cfg.Servers[0].WakeList.Add("Paluten");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Paluten")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultForcedOff.Replace("{until}", "14:00", StringComparison.Ordinal)), await Frame(s));
        await AssertClosed(s);
        Assert.Equal(0, Net.Wols);

        // ping says the same
        using var p = await Connect();
        var ps = p.GetStream();
        await ps.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
        Assert.Contains("Server is off until 14:00", (await ReadStatus(ps)).GetRawText(), StringComparison.Ordinal);

        // window over, wake works again
        Time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 14, 0, 0, TimeSpan.Zero));
        using var c2 = await Connect();
        var s2 = c2.GetStream();
        await s2.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Paluten")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s2));
        await Until(() => Net.Wols == 1);
    }

    [Fact]
    public async Task WakeListDeniesOthers()
    {
        Cfg.Servers[0].WakeList.Add("Paluten");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Zombey")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultWakeDenied), await Frame(s));
        await AssertClosed(s);
        Assert.Equal(0, Net.Wols);
    }

    [Fact]
    public async Task BlacklistDeniesWithEmptyWakeList()
    {
        Cfg.Servers[0].WakeBlacklist.Add("Zombey");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("zOMBEY")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultWakeDenied), await Frame(s));
        await AssertClosed(s);
        Assert.Equal(0, Net.Wols);
    }

    [Fact]
    public async Task BlacklistBeatsWakeList()
    {
        Cfg.Servers[0].WakeList.Add("Paluten");
        Cfg.Servers[0].WakeBlacklist.Add("Paluten");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Paluten")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultWakeDenied), await Frame(s));
        Assert.Equal(0, Net.Wols);
    }

    [Fact]
    public async Task BlacklistLetsOthersWake()
    {
        Cfg.Servers[0].WakeBlacklist.Add("Zombey");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Paluten")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s));
        await Until(() => Net.Wols == 1);
    }

    [Fact]
    public async Task BlacklistDoesNotBlockOnlineServer()
    {
        Cfg.Servers[0].WakeBlacklist.Add("Zombey");
        Net.Status = V1214;
        var server = Start();
        await server.RefreshAsync();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Zombey")));
        using var up = await Mc.AcceptTcpClientAsync();
        var seen = new byte[Handshake.Build(767, "x", 25565, 2).Length + LoginStart("Zombey").Length];
        await up.GetStream().ReadExactlyAsync(seen);
        Assert.Equal(0, Net.Wols);
    }

    [Fact]
    public async Task WakeListAllowsListedNameAnyCase()
    {
        Cfg.Servers[0].WakeList.Add("Paluten");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("pALUTEN")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s));
        await Until(() => Net.Wols == 1);
    }

    [Fact]
    public async Task WakeListWorksWithNameOnlyLoginStart()
    {
        Cfg.Servers[0].WakeList.Add("Notch");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        var login = Wire.Frame([0, 5, .. "Notch"u8]); // 1.7.10 / <= 1.18.2: name only
        await s.WriteAsync(Cat(Handshake.Build(5, "x", 25565, 2), login));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s));
        await Until(() => Net.Wols == 1);
    }

    [Fact]
    public async Task WakeListNoLoginStartNoWake()
    {
        Cfg.Servers[0].WakeList.Add("Paluten");
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), [1, 0xFF]));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultWakeDenied), await Frame(s));
        await AssertClosed(s);
        Assert.Equal(0, Net.Wols);
    }

    [Fact]
    public async Task WakeListDoesNotBlockOnlineServer()
    {
        Cfg.Servers[0].WakeList.Add("Paluten");
        Net.Status = V1214;
        var server = Start();
        await server.RefreshAsync();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Zombey")));
        using var up = await Mc.AcceptTcpClientAsync();
        var seen = new byte[Handshake.Build(767, "x", 25565, 2).Length + LoginStart("Zombey").Length];
        await up.GetStream().ReadExactlyAsync(seen);
        Assert.Equal(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Zombey")), seen);
    }
}
