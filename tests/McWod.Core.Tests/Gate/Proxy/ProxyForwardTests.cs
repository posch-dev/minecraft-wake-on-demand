using System.Net;
using System.Net.Sockets;
using System.Text;
using McWod.Core.Config;
using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Core.Tests.Gate.Proxy;

/// <summary>login while online: proxy and transfer.</summary>
public sealed class ProxyForwardTests : ProxyTestBase
{
    [Fact]
    public async Task LoginWhileOnlineForwardsBothWays()
    {
        Net.Status = V1214;
        var server = Start();
        await server.RefreshAsync();
        Assert.Equal(ServerState.Online, server.State);

        using var c = await Connect();
        var s = c.GetStream();
        var hs = Handshake.Build(767, "x", 25565, 2);
        byte[] login = [5, 0, 3, (byte)'B', (byte)'o', (byte)'b'];
        await s.WriteAsync(Cat(hs, login));

        using var up = await Mc.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
        var us = up.GetStream();
        var got = new byte[hs.Length + login.Length];
        await us.ReadExactlyAsync(got);
        Assert.Equal([.. hs, .. login], got);

        await us.WriteAsync("hello"u8.ToArray());
        var back = new byte[5];
        await s.ReadExactlyAsync(back);
        Assert.Equal("hello", Encoding.ASCII.GetString(back));
        Assert.Equal(0, Ended);

        // client hangs up -> server sees EOF -> server hangs up -> client sees EOF
        c.Client.Shutdown(SocketShutdown.Send);
        Assert.Equal(0, await us.ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(5)));
        up.Client.Shutdown(SocketShutdown.Send);
        Assert.Equal(0, await s.ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(0, Net.Wols);
        Assert.True(SpinWait.SpinUntil(() => Ended == 1, 5000));
    }

    [Fact]
    public async Task ForwardedLoginStartsWithTheProxyHeader()
    {
        Net.Status = V1214;
        ProxyProtocolOn = true;
        var server = Start();
        await server.RefreshAsync();

        using var c = await Connect();
        var hs = Handshake.Build(767, "x", 25565, 2);
        await c.GetStream().WriteAsync(hs);

        using var up = await Mc.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
        var expected = ProxyProtocol.Header(c.Client.LocalEndPoint, c.Client.RemoteEndPoint);
        var got = new byte[expected.Length + hs.Length];
        await up.GetStream().ReadExactlyAsync(got).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal([.. expected, .. hs], got);
    }

    [Theory]
    [InlineData(false, "127.0.0.1", 775)]
    [InlineData(true, "mc.example.org", 775)]
    [InlineData(true, "mc.example.org", 766)]
    [InlineData(true, "mc.example.org", 776)]
    [InlineData(true, "mc.example.org", 777)]
    [InlineData(true, "mc.example.org", 779)]
    public async Task TransferSendsClientAway(bool wan, string target, int protocol)
    {
        TransferOn = true;
        Cfg.Transfer.Host = "mc.example.org";
        Cfg.Transfer.Port = 25566;
        if (wan)
        {
            Cfg.Transfer.LocalNetworks.Add("10.0.0.0/8"); // loopback client counts as WAN now
        }

        Net.Status = V1214;
        await Start().RefreshAsync();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(protocol, "x", 25565, 2), LoginStart("Zombey")));
        Assert.Equal(ParseResult.Ok, Packets.TryReadId(await Frame(s), out var id, out _));
        Assert.Equal(2, id);
        await s.WriteAsync(new byte[] { 1, 3 });
        using var probe = await Mc.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5)); // the port check
        var expect = Packets.Transfer(target, wan ? 25566 : ((IPEndPoint)Mc.LocalEndpoint).Port, protocol);
        Assert.Equal(expect, await Frame(s));
        await AssertClosed(s);
        Assert.False(Mc.Pending());
        Assert.Equal(1, Logins);
        Assert.Equal(0, Ended);
    }

    [Fact]
    public async Task TransferWrongAckCloses()
    {
        TransferOn = true;
        Cfg.Transfer.Host = "mc.example.org";
        Net.Status = V1214;
        await Start().RefreshAsync();
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(769, "x", 25565, 2), LoginStart("Zombey")));
        await Frame(s);
        await s.WriteAsync(new byte[] { 1, 7 });
        await AssertClosed(s);
    }

    [Fact]
    public async Task TransferDeadTargetFallsBackToWake()
    {
        TransferOn = true;
        Cfg.Transfer.Host = "mc.example.org";
        Net.Status = V1214;
        await Start().RefreshAsync();
        using var dead = new DeadPort();
        Cfg.Servers[0].McPort = dead.Number; // looks online, port dead
        Net.Status = null;
        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Cat(Handshake.Build(775, "x", 25565, 2), LoginStart("Zombey")));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s)); // kick, no login success
        await Until(() => Net.Wols == 1);
    }

    [Theory]
    [InlineData(765)]
    [InlineData(780)]
    public async Task TransferOutOfRangeClientIsProxied(int protocol)
    {
        TransferOn = true;
        Cfg.Transfer.Host = "mc.example.org";
        Net.Status = V1214;
        await Start().RefreshAsync();
        using var c = await Connect();
        var hs = Handshake.Build(protocol, "x", 25565, 2);
        await c.GetStream().WriteAsync(Cat(hs, LoginStart("Zombey")));
        using var up = await Mc.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
        var got = new byte[hs.Length];
        await up.GetStream().ReadExactlyAsync(got);
        Assert.Equal(hs, got);
    }

    [Fact]
    public async Task TransferWithoutHostProxies()
    {
        TransferOn = true;
        Net.Status = V1214;
        await Start().RefreshAsync();
        using var c = await Connect();
        await c.GetStream().WriteAsync(Cat(Handshake.Build(769, "x", 25565, 2), LoginStart("Zombey")));
        using var up = await Mc.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(up);
    }

    [Fact]
    public async Task TransferOffProxiesNewClient()
    {
        Net.Status = V1214;
        await Start().RefreshAsync();
        using var c = await Connect();
        await c.GetStream().WriteAsync(Cat(Handshake.Build(769, "x", 25565, 2), LoginStart("Zombey")));
        using var up = await Mc.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(up);
    }

    [Fact]
    public async Task OnlineButGoneKicksAndWakes()
    {
        Net.Status = V1214;
        var server = Start();
        await server.RefreshAsync();
        using var dead = new DeadPort();
        Cfg.Servers[0].McPort = dead.Number; // port closed now, state still Online
        Net.Status = null;

        using var c = await Connect();
        var s = c.GetStream();
        await s.WriteAsync(Handshake.Build(767, "x", 25565, 2));
        Assert.Equal(Packets.LoginDisconnect(MotdConfig.DefaultLoginWait), await Frame(s));
        await Until(() => Net.Wols == 1);
    }

    [Fact]
    public async Task ShutdownClosesForwardedSessions()
    {
        Net.Status = V1214;
        var server = Start();
        await server.RefreshAsync();
        using var c = await Connect();
        await c.GetStream().WriteAsync(Handshake.Build(767, "x", 25565, 2));
        using var up = await Mc.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));

        await Stop.CancelAsync();
        await Run!.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, await c.GetStream().ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(5)));
    }
}
