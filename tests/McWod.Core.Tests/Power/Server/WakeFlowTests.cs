using McWod.Core;
using McWod.Remote.Backend;

namespace McWod.Core.Tests.Power.Server;

/// <summary>wake, boot and slow start of a server.</summary>
public sealed class WakeFlowTests : ServerInstanceTestBase
{
    [Fact]
    public async Task AlreadyOnlineNoWol()
    {
        Net.Status = V1214;
        var s = Make();
        Assert.True(await Drive(s.WakeAsync()));
        Assert.Equal([ServerState.Online], States);
        Assert.Equal(0, Net.Wols);
        Assert.Equal(0, Backend.Starts);
    }

    [Fact]
    public async Task NoWorldNothingStarts()
    {
        var s = Make();
        s.HasWorld = () => false;
        Assert.True(s.NoWorld);
        Assert.False(await Drive(s.WakeAsync()));
        Assert.Equal(0, Net.Wols);
        s.HasWorld = () => null;
        Assert.False(s.NoWorld);
        Assert.True(await Drive(s.WakeAsync()));
    }

    [Fact]
    public async Task WrapperSayingNoWorldIsNoBootFailure()
    {
        var s = Make();
        var seen = 0;
        s.NoWorldSeen = () => seen++;
        Backend.StartError = new BackendException("mcwod: no world yet, create one first");
        Assert.False(await Drive(s.WakeAsync()));
        Assert.Equal(1, seen);
        Assert.Equal(0, s.Failures);
        Assert.Equal(TimeSpan.Zero, s.CooldownRemaining);
        Assert.DoesNotContain(Notes, e => e.Name == "wake_failed");
        Assert.Equal(ServerState.Asleep, s.State);
    }

    [Fact]
    public async Task FullWakeFromSleep()
    {
        var s = Make();
        Assert.True(await Drive(s.WakeAsync()));
        Assert.Equal([ServerState.Waking, ServerState.Starting, ServerState.Online], States);
        Assert.Equal(1, Net.Wols);
        Assert.Equal(1, Backend.Starts);
        Assert.Equal(V1214, s.Version);
        Assert.Equal(0, s.Failures);
    }

    [Fact]
    public async Task PcUpSkipsWol()
    {
        Net.HostUp = true;
        var s = Make();
        Assert.True(await Drive(s.WakeAsync()));
        Assert.Equal([ServerState.Starting, ServerState.Online], States);
        Assert.Equal(0, Net.Wols);
    }

    [Fact]
    public async Task BootTimeout()
    {
        Net.OnWake = null;
        var s = Make();
        var t0 = Time.GetUtcNow();
        Assert.False(await Drive(s.WakeAsync()));
        Assert.True(Time.GetUtcNow() - t0 >= TimeSpan.FromSeconds(60));
        Assert.Equal([ServerState.Waking, ServerState.Asleep], States);
        Assert.Equal(0, Backend.Starts);
        Assert.Equal(1, s.Failures);
    }

    [Fact]
    public async Task SlowStartGoesOnlineWithoutAStop()
    {
        var s = await SlowStart();
        Assert.False(await Drive(s.WakeAsync("Notch"))); // joins the running start
        await Assert.ThrowsAsync<BackendException>(() => s.RestoreAsync(() => Task.FromResult("restored")));
        Time.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(ServerState.Starting, s.State);

        Net.Status = V1214;
        await Until(s, ServerState.Online);
        Assert.Equal([ServerState.Starting, ServerState.Online], States);
        Assert.Equal(1, Backend.Starts);
        Assert.Equal(0, Backend.Stops);
        Assert.Equal(["wake_started", "server_online"], Notes.Select(n => n.Name));
        Assert.Equal("Gronkh", Notes[^1].Who);
    }

    [Fact]
    public async Task SlowStartFailsWhenTheContainerExits()
    {
        var s = await SlowStart();
        Backend.Tail = "out of memory";
        Backend.Status = ServerStatus.Stopped;
        await Until(s, ServerState.Asleep);
        Assert.Equal(1, s.Failures);
        Assert.Contains("out of memory", Notes.Single(n => n.Name == "wake_failed").Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SlowStartFailsWhenThePcGoesOff()
    {
        var s = await SlowStart();
        Net.HostUp = false;
        await Until(s, ServerState.Asleep);
        Assert.Equal("PC did not respond", Notes.Single(n => n.Name == "wake_failed").Reason);
    }

    [Fact]
    public async Task SlowStartCanBeStopped()
    {
        var s = await SlowStart();
        Assert.True(await Drive(s.StopAsync()));
        Assert.Equal([ServerState.Starting, ServerState.Stopping, ServerState.Asleep], States);
        Assert.Equal(1, Backend.Stops);
        Assert.Equal(["wake_started", "server_stopped"], Notes.Select(n => n.Name));
    }

    [Fact]
    public async Task ExitedContainerFailsAtOnceWithTheLogEnd()
    {
        Net.HostUp = true;
        Backend.OnStart = null;
        Backend.Status = ServerStatus.Stopped;
        Backend.Tail = "Unknown version 26.1\nexiting";
        var s = Make();
        var t0 = Time.GetUtcNow();
        Assert.False(await Drive(s.WakeAsync()));
        Assert.True(Time.GetUtcNow() - t0 < TimeSpan.FromSeconds(10));
        Assert.Equal(1, Backend.Stops);
        Assert.Contains("Unknown version 26.1", Notes.Single(n => n.Name == "wake_failed").Reason, StringComparison.Ordinal);
        Assert.True(s.CooldownRemaining > TimeSpan.FromSeconds(50));
    }

    [Fact]
    public async Task BackendErrorFails()
    {
        Net.HostUp = true;
        Backend.StartError = new BackendException("nope");
        var s = Make();
        Assert.False(await Drive(s.WakeAsync()));
        Assert.Equal([ServerState.Starting, ServerState.Asleep], States);
        Assert.Equal(1, s.Failures);
    }

    [Fact]
    public async Task NoStartWhenWhatHasToBeSetBeforeFails()
    {
        Net.HostUp = true;
        var s = Make();
        s.BeforeStart = () => Task.FromException(new BackendException("player lists incomplete"));
        Assert.False(await Drive(s.WakeAsync()));
        Assert.Equal(0, Backend.Starts);
        Assert.Equal("whitelist and bans could not be set", Notes.Single(n => n.Name == "wake_failed").Reason);
    }

    [Fact]
    public async Task ParallelJoinsOneWake()
    {
        var up = Time.GetUtcNow() + TimeSpan.FromSeconds(10);
        Net.OnWake = null;
        Net.HostUpFunc = () => Time.GetUtcNow() >= up; // wake still running while the others join
        var s = Make();
        var joins = Enumerable.Range(0, 5).Select(_ => s.WakeAsync()).ToArray();
        Assert.All(await Drive(Task.WhenAll(joins)), Assert.True);
        Assert.Equal(1, Net.Wols);
        Assert.Equal(1, Backend.Starts);
        Assert.Equal(2, Net.Pings); // 1st check + ready check, no 2nd wake
    }
}
