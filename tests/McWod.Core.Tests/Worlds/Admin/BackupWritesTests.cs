using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public sealed class BackupWritesTests
{
    [Fact]
    public void DaysToZeroWaitsForCountAwayFromZero()
    {
        // days 7 -> 0 with count 0 -> 5: count must go first
        var order = BackupWrites.Ordered([("keep-days", "0"), ("keep-count", "5")]).Select(w => w.Key);
        Assert.Equal(["keep-count", "keep-days"], order);
    }

    [Fact]
    public void OtherOrderStaysAsIs()
    {
        var order = BackupWrites.Ordered([("keep-days", "7"), ("enabled", "on"), ("keep-count", "0")]).Select(w => w.Key);
        Assert.Equal(["keep-days", "enabled", "keep-count"], order);
    }
}
