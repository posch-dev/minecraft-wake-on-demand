using System.Net;
using McWod.Gate.Proxy;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Gate.Proxy;

public sealed class RateLimiterTests
{
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void CountsPerIpAndResetsAfterWindow()
    {
        var r = new RateLimiter(_time);
        var a = IPAddress.Parse("203.0.113.7");
        Assert.Equal(1, r.Hit(a));
        Assert.Equal(2, r.Hit(a));
        Assert.Equal(1, r.Hit(IPAddress.Parse("203.0.113.8")));
        _time.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(3, r.Hit(a));
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, r.Hit(a));
    }

    [Fact]
    public void MappedV6CountsAsV4()
    {
        var r = new RateLimiter(_time);
        r.Hit(IPAddress.Parse("203.0.113.7"));
        Assert.Equal(2, r.Hit(IPAddress.Parse("::ffff:203.0.113.7")));
    }

    [Fact]
    public void OldIpsSweptOut()
    {
        var r = new RateLimiter(_time);
        for (var i = 0; i < 100; i++)
        {
            r.Hit(new IPAddress([10, 0, 0, (byte)i]));
        }

        _time.Advance(TimeSpan.FromMinutes(1));
        r.Hit(IPAddress.Parse("203.0.113.7"));
        Assert.Equal(1, r.Tracked);
    }
}
