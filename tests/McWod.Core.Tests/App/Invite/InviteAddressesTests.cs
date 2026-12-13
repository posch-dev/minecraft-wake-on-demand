using System.Net;
using System.Net.NetworkInformation;
using McWod.App.Invite;
using McWod.Core.Config;

namespace McWod.Core.Tests.App.Invite;

public class InviteAddressesTests
{
    [Fact]
    public async Task DuckDnsIsOutsideAndAsksNoOne()
    {
        var ip = Ip("203.0.113.9", out var fake);

        var list = await For(Cfg(true), "192.168.1.50", ip);

        Assert.Equal([new InviteAddress("Inside your network", "192.168.1.50"), new InviteAddress("Outside your network", "gronkh.duckdns.org")], list);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task PublicIpWithOtherPort()
    {
        var list = await For(Cfg(false, 25570), "192.168.1.50", Ip("203.0.113.9\n", out _));

        Assert.Equal([new InviteAddress("Inside your network", "192.168.1.50:25570"), new InviteAddress("Outside your network", "203.0.113.9:25570", true)], list);
    }

    [Theory]
    [InlineData("<html>")]
    [InlineData("192.168.1.5")]
    [InlineData("::1")]
    [InlineData("203.0.113.9 x")]
    [InlineData("")]
    public async Task BadAnswerKeepsTheOtherAddress(string body)
    {
        var list = await For(Cfg(false), "192.168.1.50", Ip(body, out _));

        Assert.Equal("192.168.1.50", list[0].Address);
        Assert.Equal(new InviteAddress("Outside your network", null, false, "Could not find the public IP"), list[1]);
    }

    [Fact]
    public async Task ServerErrorAndMissingLan()
    {
        var http = new HttpClient(new Fake(() => new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        var list = await For(Cfg(false), null, new PublicIp(http, TimeProvider.System));

        Assert.All(list, a => Assert.Null(a.Address));
        Assert.Equal("Could not find the public IP", list[1].Problem);
    }

    [Fact]
    public async Task AnswerIsKeptTenMinutes()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var ip = Ip("203.0.113.9", out var fake, time);

        await ip.GetAsync(default);
        time.Advance(TimeSpan.FromMinutes(9));
        await ip.GetAsync(default);
        time.Advance(TimeSpan.FromMinutes(2));
        await ip.GetAsync(default);

        Assert.Equal(2, fake.Calls);
    }

    [Fact]
    public void LanIsTheDefaultRouteDeviceNotDockerOrVpn()
    {
        var lan = LanAddress.Pick([
            ("docker0", NetworkInterfaceType.Ethernet, true, IPAddress.Parse("172.17.0.1")),
            ("wg0", NetworkInterfaceType.Ethernet, true, IPAddress.Parse("10.8.0.2")),
            ("eth1", NetworkInterfaceType.Ethernet, false, IPAddress.Parse("10.1.1.1")),
            ("enp3s0", NetworkInterfaceType.Ethernet, true, IPAddress.Parse("192.168.1.50")),
        ]);

        Assert.Equal("192.168.1.50", lan);
    }

    [Fact]
    public void AllRealLanAddressesStayDockerAndVpnGo()
    {
        var all = LanAddress.PickAll([
            ("docker0", NetworkInterfaceType.Ethernet, true, IPAddress.Parse("172.17.0.1")),
            ("br-1a2b", NetworkInterfaceType.Ethernet, true, IPAddress.Parse("172.18.0.1")),
            ("enp3s0", NetworkInterfaceType.Ethernet, true, IPAddress.Parse("192.168.1.50")),
            ("wlan0", NetworkInterfaceType.Wireless80211, true, IPAddress.Parse("192.168.1.51")),
        ]);

        Assert.Equal(["192.168.1.50", "192.168.1.51"], all);
    }

    private static McWodConfig Cfg(bool duck, int port = 25565)
    {
        var c = new McWodConfig { Servers = [new ServerConfig()] };
        c.Watcher.ListenPort = port;
        c.DuckDns.Enabled = duck;
        c.DuckDns.Domain = "gronkh";
        return c;
    }

    private static Task<IReadOnlyList<InviteAddress>> For(McWodConfig c, string? lan, PublicIp ip) => InviteAddresses.ForAsync(c.Watcher, c.DuckDns, lan, ip, default);

    private static PublicIp Ip(string body, out Fake fake, TimeProvider? time = null)
    {
        fake = new Fake(() => new HttpResponseMessage { Content = new StringContent(body) });
        return new PublicIp(new HttpClient(fake), time ?? TimeProvider.System, "http://ip.test");
    }

    private sealed class Fake(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(answer());
        }
    }
}
