namespace McWod.Core.Tests.Power.Server;

/// <summary>cooldown and backoff between wakes.</summary>
public sealed class WakeBackoffTests : ServerInstanceTestBase
{
    [Fact]
    public async Task CooldownAfterFailureThenRetry()
    {
        Cfg.Timeouts.Boot = 2; // backoff counts from attempt start
        Net.OnWake = null;
        var s = Make();
        Assert.False(await Drive(s.WakeAsync()));
        Assert.False(await Drive(s.WakeAsync()));
        Assert.Equal(1, Net.Wols); // refused, no 2nd WoL
        Assert.Equal(1, s.Failures);

        Net.OnWake = () => Net.HostUp = true;
        Time.Advance(s.CooldownRemaining);
        Assert.True(await Drive(s.WakeAsync()));
        Assert.Equal(0, s.Failures);
        Assert.InRange(s.CooldownRemaining, TimeSpan.Zero, TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task BackoffDoublesAndIsCapped()
    {
        Cfg.Timeouts.Boot = 2;
        Net.OnWake = null;
        var s = Make();
        Assert.Equal(TimeSpan.Zero, s.CooldownRemaining);
        int[] want = [60, 120, 240, 480, 900, 900, 900];
        foreach (var w in want)
        {
            Assert.False(await Drive(s.WakeAsync()));
            Assert.InRange(s.CooldownRemaining, TimeSpan.FromSeconds(w - 5), TimeSpan.FromSeconds(w));
            Time.Advance(s.CooldownRemaining);
        }

        Assert.Equal(want.Length, s.Failures);
    }
}
