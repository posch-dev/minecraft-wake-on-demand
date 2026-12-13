using McWod.Gate.Proxy;

namespace McWod.Core.Tests.Gate.Proxy;

public sealed class TransferWaitTests
{
    [Fact]
    public void WaitsFromSetToClear()
    {
        var config = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "config.yml");
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);

        Assert.False(TransferWait.Waits(config));
        TransferWait.Set(config);
        Assert.True(TransferWait.Waits(config));
        TransferWait.Clear(config);
        Assert.False(TransferWait.Waits(config));

        Directory.Delete(Path.GetDirectoryName(config)!, true);
    }
}
