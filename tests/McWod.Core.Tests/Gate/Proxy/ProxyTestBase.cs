using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Gate.Proxy;
using McWod.Minecraft.MinecraftProtocol;
using McWod.Minecraft.Server;
using McWod.Power.Server;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Gate.Proxy;

/// <summary>a proxy on loopback with a fake server behind it, shared by the proxy tests.</summary>
public abstract class ProxyTestBase : IAsyncDisposable
{
    private protected const string RealStatus =
        "{\"version\":{\"name\":\"1.21.4\",\"protocol\":769},\"players\":{\"max\":20,\"online\":2,\"sample\":[{\"name\":\"Gronkh\",\"id\":\"00000000-0000-0000-0000-000000000001\"}]},"
        + "\"description\":\"real motd\",\"favicon\":\"data:image/png;base64,AAAA\",\"enforcesSecureChat\":true,\"preventsChatReports\":true}";

    private protected static readonly ServerVersion V1214 = new("1.21.4", 769);

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    protected ProxyTestBase()
    {
        Mc.Start();
        Cfg.Servers.Add(new ServerConfig { Ip = "127.0.0.1", McPort = ((IPEndPoint)Mc.LocalEndpoint).Port });
    }

    private protected CancellationTokenSource Stop { get; } = new();

    private protected TcpListener Mc { get; } = new(IPAddress.Loopback, 0);

    private protected FakeNet Net { get; } = new();

    private protected FakeTimeProvider Time { get; } = new();

    private protected McWodConfig Cfg { get; } = new();

    private protected List<WebhookEvent> Notes { get; } = [];

    private protected Dictionary<string, string> Values { get; } = [];

    private protected bool TransferOn { get; set; }

    private protected bool ProxyProtocolOn { get; set; }

    private protected int Logins { get; set; }

    private protected int Ended { get; set; }

    private protected bool Watch { get; set; }

    private protected Task? Run { get; set; }

    public async ValueTask DisposeAsync()
    {
        await Stop.CancelAsync();
        if (Run is not null)
        {
            await Run.WaitAsync(TimeSpan.FromSeconds(5));
        }

        _listener.Stop();
        Mc.Stop();
        Stop.Dispose();
        GC.SuppressFinalize(this);
    }

    private protected static byte[] LoginStart(string name)
    {
        var w = new System.Buffers.ArrayBufferWriter<byte>();
        VarInt.Write(w, 0);
        Wire.WriteString(w, name);
        System.Buffers.BuffersExtensions.Write(w, new byte[16]);
        return Wire.Frame(w.WrittenSpan);
    }

    private protected static byte[] Cat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();

    // closed w/o answer: EOF, or RST when unread bytes were left
    private protected static async Task AssertClosed(NetworkStream s)
    {
        try
        {
            Assert.Equal(0, await s.ReadAsync(new byte[16]).AsTask().WaitAsync(TimeSpan.FromSeconds(5)));
        }
        catch (IOException)
        {
        }
    }

    private protected static async Task<byte[]> Frame(NetworkStream s) =>
        await Wire.ReadFrameAsync(s, 1 << 20).WaitAsync(TimeSpan.FromSeconds(5)) ?? throw new EndOfStreamException();

    private protected static async Task<JsonElement> ReadStatus(NetworkStream s)
    {
        var f = await Frame(s);
        Assert.Equal(ParseResult.Ok, Packets.TryReadId(f, out var id, out var off));
        Assert.Equal(0, id);
        Assert.Equal(ParseResult.Ok, VarInt.TryRead(f.AsSpan(off), out var len, out var n));
        using var doc = JsonDocument.Parse(f.AsMemory(off + n, len));
        return doc.RootElement.Clone();
    }

    private protected static Task Until(Func<bool> cond) => Wait.Until(cond);

    private protected ServerInstance Start(string? cache = null, FakeBackend? backend = null)
    {
        var server = new ServerInstance(Cfg.Servers[0], backend ?? new FakeBackend(), Net, Time, NullLogger<ServerInstance>.Instance, cache);
        var handler = new ConnectionHandler(Cfg.Watcher, Cfg.DuckDns, Cfg.Transfer, new ServerRouter(server), Time, NullLogger<ConnectionHandler>.Instance) { MotdValues = () => Values, TransferOn = () => TransferOn, LoginForwarded = () => Logins++, LoginEnded = () => Ended++, ProxyProtocol = () => ProxyProtocolOn };
        if (Watch)
        {
            handler.Notable += (_, e) => Notes.Add(e);
        }

        _listener.Start();
        Run = new ProxyListener(handler, NullLogger<ProxyListener>.Instance).RunAsync(_listener, Stop.Token);
        return server;
    }

    private protected async Task<TcpClient> Connect()
    {
        var c = new TcpClient();
        await c.ConnectAsync((IPEndPoint)_listener.LocalEndpoint);
        return c;
    }
}
