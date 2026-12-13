using System.Buffers;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using McWod.Core.Config;
using McWod.Core.Tests.Power.Server;
using McWod.Gate.Proxy;
using McWod.Minecraft.MinecraftProtocol;
using McWod.Power.Server;

namespace McWod.Core.Tests.Gate.Proxy;

public sealed class ProxyOnlineModeTests
{
    [Fact]
    public void ServerHashMatchesVanillaExamples()
    {
        // wiki.vg: hash of "Notch", "jeb_" and "simon" with empty secret/key parts
        Assert.Equal("4ed1f46bbe04bc756bcb17c0c7ce3e4632f06a48", Sha("Notch"));
        Assert.Equal("-7c9d5b0044c130109a5d7b5fb5c317c02b4e28c1", Sha("jeb_"));
        Assert.Equal("88e16a1019277b15d58faf0541e11910eb756f6", Sha("simon"));

        static string Sha(string s) => LoginEncryption.ServerHash(System.Text.Encoding.ASCII.GetBytes(s), []);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(47)]
    [InlineData(767)]
    public void RequestAndResponseRoundTrip(int protocol)
    {
        using var rsa = RSA.Create(1024);
        var key = rsa.ExportSubjectPublicKeyInfo();
        var req = LoginEncryption.Request(key, [1, 2, 3, 4], protocol);
        Assert.Equal(ParseResult.Ok, Packets.TryReadId(req, out var id, out _));
        Assert.Equal(1, id);

        var secret = new byte[16];
        var w = new System.Buffers.ArrayBufferWriter<byte>();
        VarInt.Write(w, 1);
        Arr(w, rsa.Encrypt(secret, RSAEncryptionPadding.Pkcs1), protocol);
        Arr(w, rsa.Encrypt([1, 2, 3, 4], RSAEncryptionPadding.Pkcs1), protocol);
        Assert.True(LoginEncryption.TryParseResponse(Wire.Frame(w.WrittenSpan), protocol, out var s, out var t));
        Assert.Equal(secret, rsa.Decrypt(s, RSAEncryptionPadding.Pkcs1));
        Assert.Equal<byte>([1, 2, 3, 4], rsa.Decrypt(t!, RSAEncryptionPadding.Pkcs1));
    }

    [Fact]
    public async Task CrackedClientDoesNotWake()
    {
        var (net, kick, urls) = await Join(new HttpResponseMessage(HttpStatusCode.NoContent));
        Assert.Contains("Failed to verify username!", kick, StringComparison.Ordinal);
        Assert.Equal(0, net.Wols);
        Assert.Contains("username=Notch", Assert.Single(urls), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MojangDownDoesNotWake()
    {
        var (net, kick, _) = await Join(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Assert.Contains("Could not check your account", kick, StringComparison.Ordinal);
        Assert.Equal(0, net.Wols);
    }

    [Fact]
    public async Task RealAccountWakes()
    {
        var ok = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"id\":\"069a79f444e94726a5befca90e38aaf5\",\"name\":\"Notch\"}") };
        var (net, kick, _) = await Join(ok);
        Assert.Contains("waking up", kick, StringComparison.Ordinal);
        await Wait.Until(() => net.Wols == 1);
    }

    [Fact]
    public async Task BlacklistAppliesToVerifiedName()
    {
        var ok = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"id\":\"069a79f444e94726a5befca90e38aaf5\",\"name\":\"Notch\"}") };
        var (net, kick, _) = await Join(ok, blacklist: "Notch");
        Assert.Contains("not allowed to wake", kick, StringComparison.Ordinal);
        Assert.Equal(0, net.Wols);
    }

    private static void Arr(System.Buffers.ArrayBufferWriter<byte> w, byte[] d, int protocol)
    {
        if (protocol <= 5)
        {
            w.Write([(byte)(d.Length >> 8), (byte)d.Length]);
        }
        else
        {
            VarInt.Write(w, d.Length);
        }

        w.Write(d);
    }

    // full 1.21 online-mode login against the handler; returns the decrypted kick text
    private static async Task<(FakeNet Net, string Kick, List<string> Urls)> Join(HttpResponseMessage answer, string? blacklist = null)
    {
        var cfg = new McWodConfig();
        cfg.Servers.Add(new ServerConfig { Ip = "127.0.0.1", McPort = 1 });
        if (blacklist is not null)
        {
            cfg.Servers[0].WakeBlacklist.Add(blacklist);
        }

        var net = new FakeNet();
        var server = new McWod.Power.Server.ServerInstance(cfg.Servers[0], new FakeBackend(), net, TimeProvider.System, Microsoft.Extensions.Logging.Abstractions.NullLogger<McWod.Power.Server.ServerInstance>.Instance, null);
        var fake = new Fake(_ => answer);
        var handler = new ConnectionHandler(cfg.Watcher, cfg.DuckDns, cfg.Transfer, new ServerRouter(server), TimeProvider.System, Microsoft.Extensions.Logging.Abstractions.NullLogger<ConnectionHandler>.Instance)
        {
            OnlineMode = static _ => Task.FromResult(true),
            Session = new MojangSession(new HttpClient(fake), "http://session.test"),
        };
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        using var c = new TcpClient();
        var accept = l.AcceptSocketAsync();
        await c.ConnectAsync((IPEndPoint)l.LocalEndpoint);
        using var srv = await accept;
        var run = handler.HandleAsync(srv, CancellationToken.None);
        var s = c.GetStream();
        var ls = new System.Buffers.ArrayBufferWriter<byte>();
        VarInt.Write(ls, 0);
        Wire.WriteString(ls, "Notch");
        ls.Write(new byte[16]);
        await s.WriteAsync(Handshake.Build(767, "x", 25565, 2).Concat(Wire.Frame(ls.WrittenSpan)).ToArray());

        var req = await Wire.ReadFrameAsync(s, 1 << 16).WaitAsync(TimeSpan.FromSeconds(5)) ?? throw new EndOfStreamException();
        Assert.Equal(ParseResult.Ok, Packets.TryReadId(req, out var id, out var off));
        Assert.Equal(1, id);
        var b = req.AsSpan(off);
        Assert.Equal(ParseResult.Ok, VarInt.TryRead(b, out var sidLen, out var n));
        b = b[(n + sidLen)..];
        Assert.Equal(ParseResult.Ok, VarInt.TryRead(b, out var kl, out n));
        var key = b.Slice(n, kl).ToArray();
        b = b[(n + kl)..];
        Assert.Equal(ParseResult.Ok, VarInt.TryRead(b, out var tl, out n));
        var token = b.Slice(n, tl).ToArray();

        using var rsa = RSA.Create();
        rsa.ImportSubjectPublicKeyInfo(key, out _);
        var secret = RandomNumberGenerator.GetBytes(16);
        var w = new System.Buffers.ArrayBufferWriter<byte>();
        VarInt.Write(w, 1);
        Arr(w, rsa.Encrypt(secret, RSAEncryptionPadding.Pkcs1), 767);
        Arr(w, rsa.Encrypt(token, RSAEncryptionPadding.Pkcs1), 767);
        await s.WriteAsync(Wire.Frame(w.WrittenSpan));

        // kick is AES/CFB8 encrypted with the secret
        using var aes = Aes.Create();
        aes.Key = secret;
        var reg = (byte[])secret.Clone();
        var ks = new byte[16];
        var all = new List<byte>();
        var buf = new byte[256];
        int read;
        while ((read = await s.ReadAsync(buf).AsTask().WaitAsync(TimeSpan.FromSeconds(5))) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                aes.EncryptEcb(reg, ks, PaddingMode.None);
                all.Add((byte)(buf[i] ^ ks[0]));
                Buffer.BlockCopy(reg, 1, reg, 0, 15);
                reg[15] = buf[i];
            }
        }

        await run.WaitAsync(TimeSpan.FromSeconds(5));
        l.Stop();
        return (net, System.Text.Encoding.UTF8.GetString([.. all]), fake.Urls);
    }

    private sealed class Fake(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Urls.Add(request.RequestUri!.ToString());
            return Task.FromResult(answer(request));
        }
    }
}
