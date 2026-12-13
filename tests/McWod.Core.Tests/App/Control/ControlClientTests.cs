using System.Net.Sockets;
using McWod.App.Control;

namespace McWod.Core.Tests.App.Control;

[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ControlClientTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mcwod-" + Guid.NewGuid().ToString("N")[..8]);

    public ControlClientTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task SendsRequestAndParsesReply()
    {
        var path = Path.Combine(_dir, "c.sock");
        using var srv = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        srv.Bind(new UnixDomainSocketEndPoint(path));
        srv.Listen(1);
        var got = Task.Run(async () =>
        {
            using var c = await srv.AcceptAsync();
            using var s = new NetworkStream(c);
            using var r = new StreamReader(s);
            var line = await r.ReadLineAsync();
            await s.WriteAsync("{\"type\":\"status\",\"ok\":true,\"state\":\"online\",\"players\":[\"a\"]}\n"u8.ToArray());
            return line;
        });

        var reply = await ControlClient.SendAsync(path, "wake", TimeSpan.FromSeconds(5));
        Assert.Equal("{\"cmd\":\"wake\"}", await got);
        var status = Assert.IsType<StatusReply>(reply);
        Assert.True(status.Ok);
        Assert.Equal("online", status.State);
        Assert.Equal("a", Assert.Single(status.Players!));
    }

    [Fact]
    public async Task NoSocketIsIOException()
    {
        await Assert.ThrowsAsync<IOException>(() => ControlClient.SendAsync(Path.Combine(_dir, "none.sock"), "status", TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task TooLongPathIsIOException()
    {
        await Assert.ThrowsAsync<IOException>(() => ControlClient.SendAsync("/tmp/" + new string('a', 120), "status", TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task SilentServerTimesOut()
    {
        var path = Path.Combine(_dir, "s.sock");
        using var srv = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        srv.Bind(new UnixDomainSocketEndPoint(path));
        srv.Listen(1);
        await Assert.ThrowsAsync<IOException>(() => ControlClient.SendAsync(path, "status", TimeSpan.FromMilliseconds(200)));
    }
}
