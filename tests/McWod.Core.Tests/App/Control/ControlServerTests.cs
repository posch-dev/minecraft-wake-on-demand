using System.Net.Sockets;
using McWod.App.Control;
using McWod.Power.Sleep;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging;

namespace McWod.Core.Tests.App.Control;

/// <summary>socket, routing and the event and console streams.</summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ControlServerTests : ControlServerTestBase
{
    [Fact]
    public async Task RegularFileIsNotDeleted()
    {
        var file = Path.Combine(Dir, "config.yml");
        await File.WriteAllTextAsync(file, "keep");
        var log = new ListLogger<ControlServer>();
        var sleep = new AutoSleep(Instance, Backend, Tracker, TimeProvider.System, new ListLogger<AutoSleep>());
        await new ControlServer(Instance, Tracker, sleep, new ServerAdmin(Ssh, Backend), History, log).RunAsync(file, Cts.Token); // returns, no API
        Assert.Equal("keep", await File.ReadAllTextAsync(file));
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task StaleSocketIsReplaced()
    {
        var stale = Path.Combine(Dir, "stale.sock");
        using (var old = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
        {
            old.Bind(new UnixDomainSocketEndPoint(stale));
        }

        var log = new ListLogger<ControlServer>();
        var sleep = new AutoSleep(Instance, Backend, Tracker, TimeProvider.System, new ListLogger<AutoSleep>());
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        await new ControlServer(Instance, Tracker, sleep, new ServerAdmin(Ssh, Backend), History, log).RunAsync(stale, cts.Token);
        Assert.DoesNotContain(log.Entries, e => e.Level == LogLevel.Warning);
    }

    [Fact]
    public void SocketIsOwnerGroupOnly()
    {
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite, File.GetUnixFileMode(SocketFile));
    }

    [Fact]
    public async Task BadInput()
    {
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("nope");
        Assert.Contains("bad request", await r.ReadLineAsync());
        await w.WriteLineAsync("""{"cmd":"dance"}""");
        Assert.Contains("unknown command", await r.ReadLineAsync());
    }

    [Fact]
    public async Task NothingWakesStopsOrChangesDuringAnUninstall()
    {
        Instance.LockForUninstall();
        foreach (var cmd in new[] { "wake", "stop", "sleep", "restart", "restart-mcwod", "backup-now", "world-create", "world-delete", "set-version" })
        {
            Assert.Equal("McWOD is being uninstalled", (await Control.HandleAsync(cmd, ["a"], default)).Error);
        }

        Assert.True(((StatusReply)await Control.HandleAsync("status", [], default)).Uninstalling);
        Assert.Empty(Ssh.Sent);
        Assert.Equal(0, Backend.Starts + Backend.Stops + Backend.Suspends);
    }

    [Fact]
    public async Task EventsAsyncGivesTheSameEventsInProcess()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var events = Control.EventsAsync(cts.Token).GetAsyncEnumerator(cts.Token);
        var first = events.MoveNextAsync().AsTask();
        await Task.Delay(100, cts.Token);
        await Instance.RefreshAsync();

        Assert.True(await first);
        Assert.Equal("state", events.Current.Event);
        Assert.Equal("online", events.Current.Current);
        await events.DisposeAsync();
    }

    [Fact]
    public async Task ConsoleStreamsUntilClientLeaves()
    {
        Ssh.Lines = ["[18:50:02 INFO]: BastiGHG joined the game", "[18:50:40 INFO]: <BastiGHG> hi"];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var events = Control.ConsoleEventsAsync(cts.Token).GetAsyncEnumerator(cts.Token);
        Assert.True(await events.MoveNextAsync());
        Assert.Equal("[18:50:02 INFO]: BastiGHG joined the game", events.Current.Line);
        Assert.True(await events.MoveNextAsync());
        Assert.EndsWith("<BastiGHG> hi", events.Current.Line, StringComparison.Ordinal);
        await events.DisposeAsync();
        await Ssh.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ConsoleEndsWithReason()
    {
        Ssh.Answers["logs"] = new SshResult(1, "mcwod: data dir unknown, set MC_DATA_DIR in .env");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var events = Control.ConsoleEventsAsync(cts.Token).GetAsyncEnumerator(cts.Token);
        Assert.True(await events.MoveNextAsync());
        Assert.Equal("console_end", events.Current.Event);
        Assert.Contains("MC_DATA_DIR", events.Current.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultPath()
    {
        Assert.Equal("/x/y.sock", ControlServer.SocketPath("/x/y.sock"));
        Assert.EndsWith("mcwod.sock", ControlServer.SocketPath(string.Empty));
    }

    [Fact]
    public void ClientFallsBackToSystemSocket()
    {
        var sys = Path.GetTempFileName();
        var xdg = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        try
        {
            Environment.SetEnvironmentVariable("XDG_RUNTIME_DIR", Path.Combine(Path.GetTempPath(), "mcwod-nonexistent"));
            Assert.Equal(sys, ControlServer.ClientSocketPath(string.Empty, sys));
            Assert.Equal("/x/y.sock", ControlServer.ClientSocketPath("/x/y.sock", sys));
            Assert.Equal(sys + "2", ControlServer.ClientSocketPath(string.Empty, sys + "2")); // hidden from this user
            Assert.NotEqual("/no/such/dir/x.sock", ControlServer.ClientSocketPath(string.Empty, "/no/such/dir/x.sock"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("XDG_RUNTIME_DIR", xdg);
            File.Delete(sys);
        }
    }
}
