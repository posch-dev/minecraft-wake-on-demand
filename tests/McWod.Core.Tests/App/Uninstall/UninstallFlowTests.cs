using System.Runtime.Versioning;
using McWod.App.Control;
using McWod.App.Uninstall;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Tests;
using McWod.Core.Tests.Power.Server;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Minecraft.Server;
using McWod.Power.Server;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.Core.Tests.App.Uninstall;

[UnsupportedOSPlatform("windows")]
public sealed class UninstallFlowTests : IDisposable
{
    private static readonly Func<SshResult> Good = () => new SshResult(0, string.Empty);
    private static readonly Func<SshResult> Denied = () => throw new SshFailedException("Permission denied (publickey)");

    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-flow").FullName;
    private readonly ServerConfig _cfg = new() { Name = "mc", Ip = "192.0.2.1", Ssh = new SshConfig { User = "mc" } };
    private readonly FakeNet _net = new() { HostUp = true };
    private readonly FakeBackend _backend = new();
    private readonly FakeSshRunner _ssh = new() { Lines = ["keep backup a /b/a 1.tar.gz", "deleted world a", "uninstalled"] };
    private ServerInstance _server = null!;
    private bool _helper = true;

    private string Request => Path.Combine(_dir, ".helper-request");

    private string Mark => Path.Combine(_dir, ".uninstall");

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task ServerFirstThenTheHelperIsAsked()
    {
        _net.HostUp = false;
        _net.OnWake = () => _net.HostUp = true;
        _net.Status = new ServerVersion("1.21.4", 769);
        var flow = Make();
        await _server.RefreshAsync();
        Assert.Equal(ServerState.Online, _server.State);
        _net.Status = null;

        flow.Start("uninstall");
        await Wait.Until(() => File.Exists(Request));
        Assert.Equal("uninstall", await File.ReadAllTextAsync(Request));
        Assert.Equal(1, _net.Wols);
        Assert.Equal(["status", "uninstall"], _ssh.Sent);
        var s = flow.Status();
        Assert.Equal("device", s.Phase);
        Assert.True(s.ServerDone);
        Assert.Equal("/b/a 1.tar.gz", s.Backups["a"]);
        Assert.Contains("deleted world a", s.Steps);
        Assert.Equal(ServerState.Asleep, _server.State);

        // stays locked, the server PC has no wrapper anymore
        Assert.True(_server.Uninstalling);
        Assert.False(await _server.WakeAsync());
        Assert.False(await _server.StopAsync());
        Assert.Equal("the server is being uninstalled", _server.StopError);
        Assert.Equal(0, _backend.Starts + _backend.Stops);

        // still alive after the helper took it = it failed
        File.Delete(Request);
        await flow.Running;
        Assert.Equal("failed", flow.Status().Phase);
        Assert.Contains("journalctl", flow.Status().Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnreachableServerDeletesNothingAndIsNeverDone()
    {
        _ssh.Script.Enqueue(Denied);
        var s = await Run(Make());
        Assert.Equal("failed", s.Phase);
        Assert.Contains("nothing deleted", s.Reason, StringComparison.Ordinal);
        OnlyHere(s.Reason);
        Assert.False(File.Exists(Mark));
        Assert.False(File.Exists(Request));
        Assert.DoesNotContain("uninstall", _ssh.Sent);
        Assert.False(_server.Restoring);
    }

    [Fact]
    public async Task SleepingPcThatDoesNotWakeIsAnError()
    {
        _net.HostUp = false;
        _cfg.Timeouts.Boot = 0;
        var s = await Run(Make());
        Assert.Equal("failed", s.Phase);
        OnlyHere(s.Reason);
        Assert.Equal(1, _net.Wols);
        Assert.Empty(_ssh.Sent);
        Assert.False(File.Exists(Request));
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    public async Task BrokenConnectionIsNotDoneAlsoNotAfterARestart(int exit, bool throws)
    {
        _ssh.Lines = ["keep backup a /b/a.tar.gz"];
        _ssh.Script.Enqueue(Good);
        _ssh.Script.Enqueue(throws ? () => throw new SshFailedException("reset") : () => new SshResult(exit, string.Empty));
        Assert.Equal("failed", (await Run(Make())).Phase);

        // wrapper and key may be gone by now, or not: only a word of the server PC counts
        _ssh.Script.Enqueue(Denied);
        var s = await Run(Make());
        Assert.Equal("failed", s.Phase);
        Assert.False(s.ServerDone);
        Assert.Contains("has begun on the server PC", s.Reason, StringComparison.Ordinal);
        OnlyHere(s.Reason);
        Assert.Equal("/b/a.tar.gz", s.Backups["a"]);
        Assert.False(File.Exists(Request));

        // still there: goes on, the place of the backup is not lost
        _ssh.Lines = ["uninstalled"];
        var flow = Make();
        flow.Start("uninstall");
        await Wait.Until(() => File.Exists(Request));
        Assert.Equal("/b/a.tar.gz", flow.Status().Backups["a"]);
        File.Delete(Request);
        await flow.Running;
    }

    [Fact]
    public async Task DoneServerIsRememberedAndNotAskedAgain()
    {
        _helper = false;
        Assert.Equal("manual", (await Run(Make())).Phase);
        _ssh.Sent.Clear();

        var flow = Make();
        Assert.True(_server.Uninstalling);
        var plan = await flow.PlanAsync(default);
        Assert.True(plan.ServerDone);
        Assert.Empty(plan.ServerPlan!);
        Assert.NotEmpty(plan.DevicePlan!);
        var s = await Run(flow);
        Assert.Equal("manual", s.Phase);
        Assert.Contains("docker rm -f mcwod", s.Manual, StringComparison.Ordinal);
        Assert.Equal("/b/a 1.tar.gz", s.Backups["a"]);
        Assert.Empty(_ssh.Sent);
        Assert.False(File.Exists(Request));
    }

    [Fact]
    public async Task DoneCountsOnlyForThatServerAndUntilTheNextSetup()
    {
        _helper = false;
        await Run(Make());
        Assert.True(new UninstallMark(_dir, _cfg).ServerDone);
        Assert.False(new UninstallMark(_dir, new ServerConfig { Ip = "192.0.2.2", Ssh = _cfg.Ssh }).Begun);
        UninstallMark.Forget(Path.Combine(_dir, "config.yml"));
        Assert.False(new UninstallMark(_dir, _cfg).Begun);
    }

    [Theory]
    [InlineData("mcwod: a backup is running, try again later, nothing deleted", false)]
    [InlineData("mcwod: unknown command", false)]
    [InlineData("mcwod: cannot delete /x", true)]
    public async Task RefusalKeepsTheDeviceAndUnlocks(string answer, bool begun)
    {
        _ssh.Lines = [];
        _ssh.Script.Enqueue(Good);
        _ssh.Script.Enqueue(() => new SshResult(1, answer));
        var s = await Run(Make());
        Assert.Equal("failed", s.Phase);
        Assert.False(File.Exists(Request));
        Assert.Equal(begun, File.Exists(Mark));
        Assert.False(_server.Uninstalling);
    }

    [Fact]
    public void WrongWordStartsNothing()
    {
        Assert.Throws<BackendException>(() => Make().Start("yes"));
        Assert.Empty(_ssh.Sent);
    }

    [Fact]
    public async Task PlanChangesNothingAndHasNoTimeLimit()
    {
        _ssh.Output = "delete world a\nstay folder /d";
        var plan = await Make().PlanAsync(default);
        Assert.Equal(["delete world a", "stay folder /d"], plan.ServerPlan!);
        Assert.Equal("uninstall", plan.Word);
        Assert.Equal(Timeout.InfiniteTimeSpan, _ssh.Limit);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Theory]
    [InlineData("/var/lib/mcwod", "/etc/systemd/system/mcwod.service /etc/systemd/system/mcwod-helper.path", null)]
    [InlineData("/var/lib/mcwod", "/etc/systemd/system/mcwod.service", "sudo mcwod uninstall")]
    [InlineData("/home/x", "/etc/systemd/system/mcwod.service /etc/systemd/system/mcwod-helper.path", "started by hand")]
    public void ManualPartOfAServiceOrBareProcess(string dir, string files, string? manual)
    {
        var d = new DeviceCleanup(dir, _ => null, files.Split(' ').Contains);
        if (manual is null)
        {
            Assert.Null(d.Manual);
        }
        else
        {
            Assert.Contains(manual, d.Manual, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("case $req in uninstall) ;; esac", "run on the device: sudo mcwod update")]
    [InlineData("case $req in \"update \"*) ;; esac", null)]
    [InlineData(null, null)]
    public void OldHelperNeedsSudoUpdate(string? helper, string? manual)
    {
        var d = new DeviceCleanup("/var/lib/mcwod", _ => null, "/etc/systemd/system/mcwod.service /etc/systemd/system/mcwod-helper.path".Split(' ').Contains, p => p == "/usr/local/lib/mcwod-helper.sh" ? helper : null);
        Assert.Null(d.Manual);
        Assert.Equal(manual, d.UpdateManual);
    }

    [Theory]
    [InlineData("/var/lib/mcwod", "/etc/systemd/system/mcwod.service /etc/systemd/system/mcwod-helper.path", "run on the device: sudo sh /usr/local/lib/mcwod-helper.sh uninstall.")]
    [InlineData("/var/lib/mcwod", "/etc/systemd/system/mcwod.service", "sudo /opt/mcwod/mcwod install && sudo sh /usr/local/lib/mcwod-helper.sh uninstall.")]
    [InlineData("/config", "/.dockerenv", "docker rm -f mcwod")]
    [InlineData("/home/x", "", "delete its files in /home/x")]
    public void OnlyThisDeviceNeverNeedsTheServerPc(string dir, string files, string way)
    {
        var text = new DeviceCleanup(dir, _ => null, files.Split(' ').Contains).OnlyHere;
        Assert.Contains(way, text, StringComparison.Ordinal);
        Assert.Contains("stays, also its SSH key entry", text, StringComparison.Ordinal);
        Assert.DoesNotContain("mcwod uninstall", text, StringComparison.Ordinal);
    }

    private static void OnlyHere(string? reason)
    {
        Assert.Contains("sudo sh /usr/local/lib/mcwod-helper.sh uninstall", reason, StringComparison.Ordinal);
        Assert.Contains("stays, also its SSH key entry", reason, StringComparison.Ordinal);
    }

    private static async Task<McWod.App.Control.UninstallReply> Run(UninstallFlow flow)
    {
        flow.Start("uninstall");
        await flow.Running;
        return flow.Status();
    }

    private UninstallFlow Make()
    {
        _server = new ServerInstance(_cfg, _backend, _net, TimeProvider.System, NullLogger<ServerInstance>.Instance);
        var device = new DeviceCleanup(_dir, n => n == "MCWOD_HELPER" && _helper ? "1" : null, p => p == "/.dockerenv");
        return new UninstallFlow(_server, new ServerAdmin(_ssh, _backend), device, new UninstallMark(_dir, _cfg), TimeProvider.System) { DeviceDelay = TimeSpan.Zero };
    }
}
