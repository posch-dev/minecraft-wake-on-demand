using System.Net;
using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Core.Tests.Minecraft.MinecraftProtocol;

public sealed class ProxyProtocolTests
{
    private static readonly byte[] Sig = [0x0D, 0x0A, 0x0D, 0x0A, 0x00, 0x0D, 0x0A, 0x51, 0x55, 0x49, 0x54, 0x0A];

    [Fact]
    public void ClientAddressGoesInV4()
    {
        var h = ProxyProtocol.Header(new IPEndPoint(IPAddress.Parse("203.0.113.7"), 51000), new IPEndPoint(IPAddress.Parse("198.51.100.2"), 25565));
        Assert.Equal(Sig, h[..12]);
        Assert.Equal([0x21, 0x11, 0x00, 0x0C], h[12..16]);
        Assert.Equal([203, 0, 113, 7, 198, 51, 100, 2, 0xC7, 0x38, 0x63, 0xDD], h[16..]);
    }

    [Fact]
    public void MappedV6CountsAsV4()
    {
        var h = ProxyProtocol.Header(new IPEndPoint(IPAddress.Parse("203.0.113.7").MapToIPv6(), 1), new IPEndPoint(IPAddress.Parse("198.51.100.2").MapToIPv6(), 2));
        Assert.Equal(0x11, h[13]);
        Assert.Equal([203, 0, 113, 7], h[16..20]);
    }

    [Fact]
    public void V6IsKept()
    {
        var h = ProxyProtocol.Header(new IPEndPoint(IPAddress.Parse("2001:db8::7"), 1), new IPEndPoint(IPAddress.Parse("198.51.100.2"), 2));
        Assert.Equal([0x21, 0x21, 0x00, 0x24], h[12..16]);
        Assert.Equal(52, h.Length);
        Assert.Equal(IPAddress.Parse("2001:db8::7").GetAddressBytes(), h[16..32]);
    }

    [Fact]
    public void OwnConnectionIsLocal()
    {
        var h = ProxyProtocol.Header(null, null);
        Assert.Equal([0x20, 0x00, 0x00, 0x00], h[12..]);
        Assert.Equal(16, h.Length);
    }
}
