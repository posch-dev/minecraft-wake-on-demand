using McWod.App.Settings;

namespace McWod.Core.Tests.App.Settings;

public class NumberSettingParseTests
{
    [Fact]
    public void MinusCountsWhenMinIsNegative()
    {
        var n = new NumberSetting("Fire spread radius", 0, -1, 128);
        Assert.True(n.TryParse("-1", out var v));
        Assert.Equal(-1, v);
        Assert.False(n.TryParse("-2", out _));
        Assert.False(n.TryParse("-", out _));
    }

    [Fact]
    public void MinusRefusedWhenMinIsNotNegative()
    {
        var n = new NumberSetting("Idle minutes", 10, 0, 120);
        Assert.False(n.TryParse("-1", out _));
        Assert.True(n.TryParse("120", out _));
        Assert.False(n.TryParse("121", out _));
    }
}
