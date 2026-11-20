using McWod.Host.Net;

namespace McWod.Core.Tests.Host.Net;

public class LanScanTests
{
    [Theory]
    [InlineData(0, 0, "No active network found")]
    [InlineData(1, 0, "No devices found")]
    [InlineData(2, 3, "Found 3 devices, pick one")]
    public void MessageSaysWhatHappened(int networks, int found, string expected) =>
        Assert.Equal(expected, LanScan.Message(networks, found));
}
