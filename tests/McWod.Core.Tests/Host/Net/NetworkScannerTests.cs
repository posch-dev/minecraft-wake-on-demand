using System.Net;
using McWod.Host.Net;

namespace McWod.Core.Tests.Host.Net;

public class NetworkScannerTests
{
    [Fact]
    public void Slash24HasNoOwnNetworkBroadcast()
    {
        var h = NetworkScanner.Hosts(IPAddress.Parse("192.168.1.50"), 24);
        Assert.Equal(253, h.Count);
        Assert.Equal("192.168.1.1", h[0].ToString());
        Assert.Equal("192.168.1.254", h[^1].ToString());
        Assert.DoesNotContain(h, x => x.ToString() == "192.168.1.50");
    }

    [Fact]
    public void GatewayIsLeftOut()
    {
        var h = NetworkScanner.Hosts(IPAddress.Parse("192.168.1.50"), 24, IPAddress.Parse("192.168.1.1"));
        Assert.Equal(252, h.Count);
        Assert.Equal("192.168.1.2", h[0].ToString());
        Assert.DoesNotContain(h, x => x.ToString() is "192.168.1.0" or "192.168.1.255" or "192.168.1.50");
    }

    [Fact]
    public void TableCutsLongNamesAndSizesTheColumn()
    {
        var (head, rows) = NetworkScanner.Table(
        [
            new ScanHit("a-very-long-hostname.fritz.box", "192.168.1.20", "AA:BB:CC:DD:EE:01"),
            new ScanHit(string.Empty, "192.168.1.30", "AA:BB:CC:DD:EE:02"),
        ]);
        Assert.Equal("a-very-long-hostname.f...  192.168.1.20     AA:BB:CC:DD:EE:01", rows[0]);
        Assert.Equal(new string(' ', 25) + "  192.168.1.30     AA:BB:CC:DD:EE:02", rows[1]);
        Assert.StartsWith("Name" + new string(' ', 23) + "IP", head, StringComparison.Ordinal);
    }

    [Fact]
    public void TableShortNamesKeepTheColumnNarrow()
    {
        var (head, rows) = NetworkScanner.Table([new ScanHit("pc", "192.168.1.20", "AA:BB:CC:DD:EE:01")]);
        Assert.Equal("Name  IP               MAC", head);
        Assert.Equal("pc    192.168.1.20     AA:BB:CC:DD:EE:01", rows[0]);
    }

    [Fact]
    public void BigNetworkShrinksToSlash24AroundOwn()
    {
        var h = NetworkScanner.Hosts(IPAddress.Parse("10.1.7.9"), 8);
        Assert.Equal(253, h.Count);
        Assert.All(h, x => Assert.StartsWith("10.1.7.", x.ToString(), StringComparison.Ordinal));
        Assert.Equal("10.1.7.0/24", NetworkScanner.Cidr(IPAddress.Parse("10.1.7.9"), 8));
    }

    [Fact]
    public void SmallNetworkStaysSmall()
    {
        var h = NetworkScanner.Hosts(IPAddress.Parse("192.168.1.130"), 26);
        Assert.Equal(61, h.Count);
        Assert.Equal("192.168.1.129", h[0].ToString());
        Assert.Equal("192.168.1.128/26", NetworkScanner.Cidr(IPAddress.Parse("192.168.1.130"), 26));
        Assert.Empty(NetworkScanner.Hosts(IPAddress.Parse("192.168.1.130"), 31));
        Assert.Empty(NetworkScanner.Hosts(IPAddress.Parse("192.168.1.130"), 32));
    }

    [Fact]
    public async Task HitsNeedAMacAreSortedAndReportProgress()
    {
        var hosts = NetworkScanner.Hosts(IPAddress.Parse("192.168.1.1"), 24);
        var last = 0;
        var hits = await NetworkScanner.ScanAsync(
            hosts,
            (_, _) => Task.CompletedTask,
            ip => ip switch { "192.168.1.100" => "AA:BB:CC:DD:EE:02", "192.168.1.20" => "AA:BB:CC:DD:EE:01", _ => null },
            (ip, _) => Task.FromResult<string?>(ip.ToString() == "192.168.1.20" ? "pc.lan" : null),
            (d, t) =>
            {
                Assert.Equal(hosts.Count, t);
                Interlocked.Exchange(ref last, Math.Max(last, d));
            },
            CancellationToken.None);
        Assert.Equal(["192.168.1.20", "192.168.1.100"], hits.Select(h => h.Ip));
        Assert.Equal("pc.lan", hits[0].Name);
        Assert.Equal(string.Empty, hits[1].Name);
        Assert.Equal(hosts.Count, last);
    }

    [Fact]
    public async Task CancelStopsTheScan()
    {
        using var cts = new CancellationTokenSource();
        var hosts = NetworkScanner.Hosts(IPAddress.Parse("192.168.1.1"), 24);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => NetworkScanner.ScanAsync(
            hosts,
            async (_, t) =>
            {
                await cts.CancelAsync();
                await Task.Delay(Timeout.Infinite, t);
            },
            _ => null,
            (_, _) => Task.FromResult<string?>(null),
            null,
            cts.Token));
    }
}
