using System.Net;
using McWod.Host.Net;

namespace McWod.Core.Tests.Host.Net;

public sealed class LocalNetworksTests
{
    [Theory]
    [InlineData("192.168.1.20", true)]
    [InlineData("10.1.2.3", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("172.16.0.5", true)]
    [InlineData("172.31.255.1", true)]
    [InlineData("169.254.3.4", true)]
    [InlineData("::1", true)]
    [InlineData("fd00::5", true)]
    [InlineData("::ffff:192.168.1.20", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("203.0.113.7", false)]
    [InlineData("172.32.0.1", false)]
    [InlineData("2001:db8::1", false)]
    public void DefaultIsPrivateRanges(string ip, bool local) =>
        Assert.Equal(local, new LocalNetworks([]).Contains(IPAddress.Parse(ip)));

    [Theory]
    [InlineData("192.168.1.50", true)]
    [InlineData("::ffff:192.168.1.50", true)]
    [InlineData("10.0.0.5", false)] // private but outside the list
    [InlineData("127.0.0.1", false)]
    public void ConfiguredListReplacesDefault(string ip, bool local) =>
        Assert.Equal(local, new LocalNetworks(["192.168.1.0/24"]).Contains(IPAddress.Parse(ip)));
}
