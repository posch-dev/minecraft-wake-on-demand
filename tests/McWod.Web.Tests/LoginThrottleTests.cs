using Microsoft.Extensions.Time.Testing;

namespace McWod.Web.Tests;

public sealed class LoginThrottleTests
{
    private readonly FakeTimeProvider time = new();

    [Fact]
    public void ThreeFreeThenDoublingWaitPerIp()
    {
        var t = new LoginThrottle(time);
        for (var i = 0; i < 3; i++)
        {
            t.Failed("192.168.1.50");
        }

        Assert.Equal(TimeSpan.Zero, t.Wait("192.168.1.50"));
        t.Failed("192.168.1.50");
        Assert.Equal(TimeSpan.FromSeconds(2), t.Wait("192.168.1.50"));
        t.Failed("192.168.1.50");
        Assert.Equal(TimeSpan.FromSeconds(4), t.Wait("192.168.1.50"));
        Assert.Equal(TimeSpan.Zero, t.Wait("192.168.1.51"));
    }

    [Fact]
    public void OneRunningTryPerIp()
    {
        var t = new LoginThrottle(time);

        Assert.True(t.Enter("192.168.1.50"));
        Assert.False(t.Enter("192.168.1.50"));
        Assert.True(t.Enter("192.168.1.51"));
        t.Leave("192.168.1.50");
        Assert.True(t.Enter("192.168.1.50"));
    }

    [Fact]
    public void WaitStopsAtFiveMinutesAndSuccessResets()
    {
        var t = new LoginThrottle(time);
        for (var i = 0; i < 20; i++)
        {
            t.Failed("192.168.1.50");
        }

        Assert.Equal(TimeSpan.FromMinutes(5), t.Wait("192.168.1.50"));
        t.Succeeded("192.168.1.50");
        Assert.Equal(TimeSpan.Zero, t.Wait("192.168.1.50"));
    }
}
