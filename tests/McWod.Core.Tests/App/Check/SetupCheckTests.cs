using System.Net;
using System.Net.Sockets;
using McWod.App.Check;
using McWod.Core.Config;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.App.Check;

[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class SetupCheckTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mcwod-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly List<CheckLine> _lines = [];

    public SetupCheckTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task AllGood()
    {
        var fails = await Run(Cfg(), new FakeSshRunner("stopped"), up: true);
        Assert.Equal(0, fails);
        Assert.Contains(_lines, l => l.Level == CheckLevel.Ok && l.Text == "container is stopped");
    }

    [Fact]
    public async Task AsleepIsNotAFailure()
    {
        var runner = new FakeSshRunner("x");
        var fails = await Run(Cfg(), runner, up: false);
        Assert.Equal(0, fails);
        Assert.Empty(runner.Sent);
        Assert.Contains(_lines, l => l.Level == CheckLevel.Info && l.Text.Contains("asleep", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WrapperRefusalFails()
    {
        Assert.Equal(1, await Run(Cfg(), new FakeSshRunner("status: not found", 127), up: true));
    }

    [Fact]
    public async Task DockerWithoutRightsIsNamed()
    {
        Assert.Equal(1, await Run(Cfg(), new FakeSshRunner("mcwod: docker does not answer", 1), up: true));
        Assert.Contains(_lines, l => l.Level == CheckLevel.Fail && l.Text == "login works, but docker does not answer");
    }

    [Fact]
    public async Task SshErrorFails()
    {
        Assert.Equal(1, await Run(Cfg(), Down(), up: true));
    }

    [Fact]
    public async Task MissingKeyFailsThenFixMakesIt()
    {
        var cfg = Cfg();
        File.Delete(cfg.Servers[0].Ssh.KeyPath);
        Assert.Equal(1, await Run(cfg, new FakeSshRunner("running"), up: false));
        Assert.False(File.Exists(cfg.Servers[0].Ssh.KeyPath));

        _lines.Clear();
        Assert.Equal(0, await Run(cfg, new FakeSshRunner("running"), up: false, fix: true));
        Assert.True(File.Exists(cfg.Servers[0].Ssh.KeyPath));
    }

    [Fact]
    public async Task OpenKeyFailsThenFixTightens()
    {
        var cfg = Cfg();
        var key = cfg.Servers[0].Ssh.KeyPath;
        File.SetUnixFileMode(key, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
        Assert.Equal(1, await Run(cfg, Down(), up: false));

        _lines.Clear();
        Assert.Equal(0, await Run(cfg, Down(), up: false, fix: true));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(key));
    }

    [Fact]
    public async Task BusyListenPortOnlyWarns()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        try
        {
            var cfg = Cfg();
            cfg.Watcher.ListenPort = ((IPEndPoint)l.LocalEndpoint).Port;
            Assert.Equal(0, await Run(cfg, Down(), up: false));
            Assert.Contains(_lines, x => x.Level == CheckLevel.Warn);
        }
        finally
        {
            l.Stop();
        }
    }

    [Fact]
    public async Task BadMacFails()
    {
        var cfg = Cfg();
        cfg.Servers[0].Mac = "nope";
        Assert.Equal(1, await Run(cfg, Down(), up: false));
    }

    [Fact]
    public async Task DuckRejectedFails()
    {
        var cfg = Cfg();
        cfg.DuckDns = new DuckDnsConfig { Enabled = true, Domain = "example", Token = "t" };
        var checker = new SetupCheck(cfg, Down(), (_, _, _) => Task.FromResult(false), (_, _) => Task.FromResult(false), false, _lines.Add);
        Assert.Equal(1, await checker.RunAsync());
    }

    [Fact]
    public void ServerOutputLosesControlCharsAndIsCapped()
    {
        Assert.Equal("[31mred", SetupCheck.Clean("\u001b[31mred\r\n"));
        Assert.Equal(203, SetupCheck.Clean(new string('a', 500)).Length);
    }

    [Fact]
    public async Task WrapperGarbageIsPrintedClean()
    {
        await Run(Cfg(), new FakeSshRunner("\u001b[2Jboom", 1), up: true);
        Assert.Contains(_lines, l => l.Level == CheckLevel.Fail && l.Text.EndsWith("[2Jboom", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ShowsLoginKeyFingerprintAndSaysWhenNoHostKeyIsKnown()
    {
        var cfg = Cfg();
        cfg.Servers[0].Ssh.KnownHosts = Path.Combine(_dir, "kh");
        await Run(cfg, Down(), up: false);
        Assert.Contains(_lines, l => l.Text.StartsWith("login key fingerprint SHA256:", StringComparison.Ordinal));
        Assert.Contains(_lines, l => l.Text.Contains("does not exist yet", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ShowsStoredHostKeyFingerprint()
    {
        var cfg = Cfg();
        var kh = Path.Combine(_dir, "kh");
        var blob = new byte[] { 1, 2, 3 };
        File.WriteAllText(kh, $"192.168.1.50 ssh-ed25519 {Convert.ToBase64String(blob)}\n");
        cfg.Servers[0].Ssh.KnownHosts = kh;
        await Run(cfg, Down(), up: false);
        Assert.Contains(_lines, l => l.Text == "stored server host key ssh-ed25519 " + KnownHosts.Fingerprint(blob));
    }

    // ssh can't connect
    private static FakeSshRunner Down() => new() { Throw = new SshFailedException("SSH to x failed") };

    private McWodConfig Cfg()
    {
        var key = Path.Combine(_dir, "key");
        SshKey.Ensure(key);
        var s = new ServerConfig { Ip = "192.168.1.50", Mac = "AA:BB:CC:DD:EE:FF", Ssh = new SshConfig { User = "mc", KeyPath = key } };
        return new McWodConfig { Servers = { s }, Watcher = { ListenAddress = "127.0.0.1", ListenPort = 0 } };
    }

    private Task<int> Run(McWodConfig cfg, ISshRunner ssh, bool up, bool fix = false) =>
        new SetupCheck(cfg, ssh, (_, _, _) => Task.FromResult(up), (_, _) => Task.FromResult(true), fix, _lines.Add).RunAsync();
}
