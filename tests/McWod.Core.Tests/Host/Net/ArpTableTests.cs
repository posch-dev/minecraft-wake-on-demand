using McWod.Host.Net;

namespace McWod.Core.Tests.Host.Net;

public class ArpTableTests
{
    private const string Sample =
        "IP address       HW type     Flags       HW address            Mask     Device\n" +
        "192.168.1.50     0x1         0x2         aa:bb:cc:dd:ee:01     *        eth0\n" +
        "192.168.1.51     0x1         0x0         00:00:00:00:00:00     *        eth0\n";

    [Fact]
    public void ParseFound() => Assert.Equal("AA:BB:CC:DD:EE:01", ArpTable.Parse(Sample, "192.168.1.50"));

    [Fact]
    public void ParseNullMacIsMissing() => Assert.Null(ArpTable.Parse(Sample, "192.168.1.51"));

    [Fact]
    public void ParseUnknown() => Assert.Null(ArpTable.Parse(Sample, "192.168.1.5"));

    [Fact]
    public void LookupNoFile() => Assert.Null(ArpTable.Lookup("192.168.1.50", "/nonexistent/arp"));
}
