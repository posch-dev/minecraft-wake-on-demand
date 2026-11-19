using System.Net;
using System.Net.Sockets;
using McWod.Core.Net;

namespace McWod.Core.Tests.Net;

public class WakeOnLanTests
{
    [Fact]
    public void BuildPacketLayout()
    {
        var p = WakeOnLan.BuildPacket("aa:bb:cc:dd:ee:01");
        Assert.Equal(102, p.Length);
        Assert.All(p[..6], b => Assert.Equal(0xFF, b));
        for (var i = 0; i < 16; i++)
        {
            Assert.Equal(new byte[] { 0xAA, 0xBB, 0xCC, 0xDD, 0xEE, 0x01 }, p[(6 + (i * 6))..(12 + (i * 6))]);
        }
    }

    [Fact]
    public void BuildPacketDashesOk() => Assert.Equal(102, WakeOnLan.BuildPacket("AA-BB-CC-DD-EE-01").Length);

    [Theory]
    [InlineData("")]
    [InlineData("aa:bb:cc")]
    public void BuildPacketBadMac(string mac) => Assert.Throws<ArgumentException>(() => WakeOnLan.BuildPacket(mac));

    [Fact]
    public async Task SendAsyncArrivesOnLocalListener()
    {
        using var listener = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)listener.Client.LocalEndPoint!).Port;
        await WakeOnLan.SendAsync("AA:BB:CC:DD:EE:01", "127.0.0.1", false, port);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var got = await listener.ReceiveAsync(cts.Token);
        Assert.Equal(WakeOnLan.BuildPacket("AA:BB:CC:DD:EE:01"), got.Buffer);
    }
}
