using System.Text;
using System.Text.Json;
using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Core.Tests.Gate.Proxy;

/// <summary>status ping: sleep and live MOTD, icon, version.</summary>
public sealed class ProxyStatusTests : ProxyTestBase
{
    [Fact]
    public async Task StatusWhileAsleep()
    {
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Handshake.Build(767, "example.duckdns.org", 25565, 1));
        await s.WriteAsync(Packets.StatusRequest());
        var status = await ReadStatus(s);
        Assert.Contains("McWOD: server asleep", status.GetProperty("description").GetRawText(), StringComparison.Ordinal);
        Assert.Equal(767, status.GetProperty("version").GetProperty("protocol").GetInt32());
        Assert.Equal("McWOD", status.GetProperty("version").GetProperty("name").GetString());
        Assert.Equal(10, status.GetProperty("players").GetProperty("max").GetInt32());

        await s.WriteAsync(Packets.Pong(42));
        Assert.True(Packets.TryParsePing(await Frame(s), out var pong) == ParseResult.Ok);
        Assert.Equal(42, pong);
        Assert.Equal(0, Net.Wols);
    }

    [Fact]
    public async Task PingWithoutStatusRequestGetsPong()
    {
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.Pong(99)));
        Assert.True(Packets.TryParsePing(await Frame(s), out var pong) == ParseResult.Ok);
        Assert.Equal(99, pong);
    }

    [Fact]
    public async Task LegacyPingIsClosedAtOnce()
    {
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(new byte[] { 0xFE, 0x01, 0xFA });
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        // unread 3rd byte may make the close a reset; timeout still fails
        var n = 0;
        try
        {
            n = await s.ReadAsync(new byte[16], cts.Token);
        }
        catch (IOException)
        {
        }

        Assert.Equal(0, n);
    }

    [Fact]
    public async Task StatusAllInOneSegmentShowsLearnedVersion()
    {
        var cache = Path.GetTempFileName();
        await File.WriteAllTextAsync(cache, """{"name":"1.21.4","protocol":769}""");
        Start(cache);
        File.Delete(cache);
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest(), Packets.Pong(7)));
        var status = await ReadStatus(s);
        Assert.Equal("1.21.4", status.GetProperty("version").GetProperty("name").GetString());
        Assert.Equal(769, status.GetProperty("version").GetProperty("protocol").GetInt32());
        Assert.True(Packets.TryParsePing(await Frame(s), out var pong) == ParseResult.Ok);
        Assert.Equal(7, pong);
    }

    [Fact]
    public async Task HandshakeSplitByteByByte()
    {
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        foreach (var b in Handshake.Build(767, "example.duckdns.org", 25565, 1))
        {
            await s.WriteAsync(new[] { b });
            await s.FlushAsync();
            await Task.Delay(2);
        }

        await s.WriteAsync(Packets.StatusRequest());
        Assert.Contains("asleep", (await ReadStatus(s)).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task StatusWhileWakingShowsStarting()
    {
        using var gate = new ManualResetEventSlim();
        Net.OnWake = gate.Wait;
        var server = Start();
        _ = server.WakeAsync();
        await Until(() => server.State == ServerState.Waking);

        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
        Assert.Contains("McWOD: server starting", (await ReadStatus(s)).GetRawText(), StringComparison.Ordinal);
        gate.Set();
    }

    [Fact]
    public async Task FailedStartShowsItsRetryInPingAndLogin()
    {
        Net.HostUp = true;
        var server = Start(backend: new FakeBackend { StartError = new BackendException("boom") });
        Assert.False(await server.WakeAsync());
        Assert.True(server.Failures > 0);

        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
        Assert.StartsWith("Start failed, retrying in", (await ReadStatus(s)).GetProperty("description").GetProperty("text").GetString(), StringComparison.Ordinal);

        using var c2 = await Connect();
        var s2 = c2.GetStream();
        await s2.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 2), LoginStart("Notch")));
        var kick = await Frame(s2);
        Assert.Contains("Start failed, retrying in", Encoding.UTF8.GetString(kick), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SameMotdModeShowsOnlineTextWhileAsleep()
    {
        Cfg.Servers[0].Look.MotdMode = "same";
        Start();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
        Assert.Contains("McWOD: server online", (await ReadStatus(s)).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task StatusCarriesTheBadgedIcon()
    {
        var file = Path.Combine(Path.GetTempPath(), $"mcwod-icon-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(file, Look.TestPng.Solid(64));
        try
        {
            Cfg.Servers[0].Look.Icon = file;
            using var gate = new ManualResetEventSlim();
            Net.OnWake = gate.Wait;
            var server = Start();
            using var c = await Connect();
            var s = c.GetStream();
            await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
            var asleep = (await ReadStatus(s)).GetProperty("favicon").GetString();
            Assert.StartsWith("data:image/png;base64,", asleep, StringComparison.Ordinal);

            _ = server.WakeAsync();
            await Until(() => server.State == ServerState.Waking);
            using var c2 = await Connect();
            var s2 = c2.GetStream();
            await s2.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
            Assert.NotEqual(asleep, (await ReadStatus(s2)).GetProperty("favicon").GetString());
            gate.Set();
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task StatusWhileOnlineIsOursWithRealPlayersAndVersion()
    {
        Net.Status = V1214;
        Net.StatusJson = RealStatus;
        var server = Start();
        await server.RefreshAsync();

        var status = await OnlineStatus();
        Assert.Contains("McWOD: server online", status.GetProperty("description").GetRawText(), StringComparison.Ordinal);
        Assert.False(status.TryGetProperty("favicon", out _)); // no look.icon set, the server's own never shows
        Assert.Equal(2, status.GetProperty("players").GetProperty("online").GetInt32());
        Assert.Equal("Gronkh", status.GetProperty("players").GetProperty("sample")[0].GetProperty("name").GetString());
        Assert.Equal(769, status.GetProperty("version").GetProperty("protocol").GetInt32());
        Assert.True(status.GetProperty("enforcesSecureChat").GetBoolean());
        Assert.True(status.GetProperty("preventsChatReports").GetBoolean());
    }

    [Fact]
    public async Task StatusWhileOnlineCarriesOurIcon()
    {
        var file = Path.Combine(Path.GetTempPath(), $"mcwod-icon-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(file, Look.TestPng.Solid(64));
        try
        {
            Cfg.Servers[0].Look.Icon = file;
            Net.Status = V1214;
            Net.StatusJson = RealStatus;
            await Start().RefreshAsync();
            var icon = (await OnlineStatus()).GetProperty("favicon").GetString();
            Assert.NotEqual("data:image/png;base64,AAAA", icon);
            Assert.StartsWith("data:image/png;base64,", icon, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task OnlineStatusIsCachedBetweenPings()
    {
        Net.Status = V1214;
        Net.StatusJson = RealStatus;
        await Start().RefreshAsync();

        await OnlineStatus();
        await OnlineStatus();
        Assert.Equal(1, Net.JsonFetches);
        Time.Advance(TimeSpan.FromSeconds(6));
        await OnlineStatus();
        Assert.Equal(2, Net.JsonFetches);
    }

    [Fact]
    public async Task OnlineButNoStatusAnswerFallsBackToOurText()
    {
        Net.Status = V1214;
        var server = Start();
        await server.RefreshAsync();

        Assert.Contains("McWOD: server asleep", (await OnlineStatus()).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task StatusDuringARestoreSaysSoAndDoesNotInviteToJoin()
    {
        var server = Start();
        var end = new TaskCompletionSource<string>();
        var restore = server.RestoreAsync(() => end.Task);

        var text = (await OnlineStatus()).GetProperty("description").GetRawText();
        Assert.Contains("A backup is being restored", text, StringComparison.Ordinal);

        end.SetResult("ok");
        await restore;
        Assert.Contains("McWOD: server asleep", (await OnlineStatus()).GetRawText(), StringComparison.Ordinal);
    }

    private async Task<JsonElement> OnlineStatus()
    {
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(767, "x", 25565, 1), Packets.StatusRequest()));
        return await ReadStatus(s);
    }
}
