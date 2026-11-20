using System.Net;
using System.Net.Sockets;
using McWod.Minecraft.MinecraftProtocol;
using McWod.Minecraft.Server;

namespace McWod.Core.Tests.Minecraft.Server;

public sealed class StatusProbeTests
{
    [Fact]
    public async Task RunningServerGivesVersion()
    {
        var v = await Serve(Packets.StatusResponse("{\"text\":\"hi\"}", 20, 3, null, "1.21.4", 769));
        Assert.Equal(new ServerVersion("1.21.4", 769), v);
    }

    [Fact]
    public async Task SilentPortGivesNull()
    {
        using var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        Assert.Null(await StatusProbe.PingAsync("127.0.0.1", port, TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public async Task ClosedPortGivesNull()
    {
        using var dead = new DeadPort();
        Assert.Null(await StatusProbe.PingAsync("127.0.0.1", dead.Number, TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task WrongPacketIdGivesNull()
    {
        Assert.Null(await Serve(Wire.Frame([0x05, 0x00])));
    }

    [Fact]
    public async Task BadJsonStillCountsAsAnswer()
    {
        Assert.Equal(new ServerVersion(string.Empty, 0), await Serve(Wire.Frame([0x00, 0x03, (byte)'{', (byte)'x', (byte)'!'])));
    }

    private static async Task<ServerVersion?> Serve(byte[] answer)
    {
        using var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var c = await l.AcceptTcpClientAsync();
            var s = c.GetStream();
            Assert.NotNull(await Wire.ReadFrameAsync(s, 2048)); // handshake
            Assert.NotNull(await Wire.ReadFrameAsync(s, 2048)); // status request
            await s.WriteAsync(answer);
        });
        var v = await StatusProbe.PingAsync("127.0.0.1", port, TimeSpan.FromSeconds(5));
        await server;
        return v;
    }
}
