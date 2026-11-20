using System.Net;
using System.Net.Sockets;
using McWod.Host.Net;

namespace McWod.Core.Tests.Host.Net;

public class PortProbeTests
{
    [Fact]
    public async Task OpenTrue()
    {
        using var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        Assert.True(await PortProbe.IsOpenAsync("127.0.0.1", port, TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task ClosedFalse()
    {
        using var dead = new DeadPort();
        Assert.False(await PortProbe.IsOpenAsync("127.0.0.1", dead.Number, TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task CancelThrows()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => PortProbe.IsOpenAsync("127.0.0.1", 9, TimeSpan.FromSeconds(2), cts.Token));
    }
}
