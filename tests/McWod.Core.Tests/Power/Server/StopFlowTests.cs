using McWod.Core;
using McWod.Power.Server;
using McWod.Remote.Backend;

namespace McWod.Core.Tests.Power.Server;

/// <summary>stop of a server, also while it starts, and refresh.</summary>
public sealed class StopFlowTests : ServerInstanceTestBase
{
    [Fact]
    public async Task StopEndsTheWaitOfAStart()
    {
        Cfg.Timeouts.McReady = 100_000;
        Net.HostUp = true;
        Backend.OnStart = null;
        Backend.OnStop = () => Backend.Status = ServerStatus.Stopped;
        var s = Make();
        var wake = s.WakeAsync("Gronkh");
        await Started();
        var t0 = Time.GetUtcNow();

        Assert.True(await Drive(s.StopAsync()));
        Assert.False(await Drive(wake));
        Assert.True(Time.GetUtcNow() - t0 < TimeSpan.FromSeconds(5000));
        Assert.True(s.StartStopped);
        Assert.Equal([ServerState.Starting, ServerState.Stopping, ServerState.Asleep], States);
        Assert.Equal(["wake_started", "server_stopped"], Notes.Select(n => n.Name));
        Assert.Equal(0, s.Failures);
        Assert.Equal(TimeSpan.Zero, s.CooldownRemaining);
        Assert.Equal(1, Backend.Stops);

        Backend.Status = ServerStatus.Running;
        Backend.OnStart = () => Net.Status = V1214;
        Assert.True(await Drive(s.WakeAsync()));
        Assert.False(s.StartStopped);
    }

    [Fact]
    public async Task StopWhileThePcBootsStartsNothing()
    {
        Cfg.Timeouts.Boot = 100_000;
        Net.OnWake = null;
        var s = Make();
        var wake = s.WakeAsync();
        for (var i = 0; Net.Wols == 0 && i < 5000; i++)
        {
            await Task.Delay(1);
        }

        Assert.True(await Drive(s.StopAsync()));
        Assert.False(await Drive(wake));
        Assert.Equal([ServerState.Waking, ServerState.Asleep], States);
        Assert.Equal(0, Backend.Starts);
        Assert.Equal(0, s.Failures);
        Assert.DoesNotContain(Notes, n => n.Name == "wake_failed");
    }

    [Fact]
    public async Task StopLetsARunningStartCommandFinish()
    {
        Net.HostUp = true;
        var s = Make();
        var prepare = new TaskCompletionSource();
        s.BeforeStart = () => prepare.Task;
        var wake = s.WakeAsync();
        for (var i = 0; s.State != ServerState.Starting && i < 5000; i++)
        {
            await Task.Delay(1);
        }

        Backend.Status = ServerStatus.Stopped;
        var stop = s.StopAsync();
        Assert.False(stop.IsCompleted);
        prepare.SetResult();
        Assert.True(await Drive(stop));
        Assert.False(await Drive(wake));
        Assert.Equal(0, Backend.Starts);
        Assert.Equal(["wake_started"], Notes.Select(n => n.Name));
    }

    [Fact]
    public async Task IdleStopDoesNotEndAStart()
    {
        Net.HostUp = true;
        Backend.OnStart = null;
        var s = Make();
        var wake = s.WakeAsync();
        await Started();
        var t0 = Time.GetUtcNow();
        var stop = s.StopAsync(StopCause.Idle);
        Assert.False(await Drive(wake));
        Assert.True(Time.GetUtcNow() - t0 >= TimeSpan.FromSeconds(28));
        Assert.False(s.StartStopped);
        Assert.True(await Drive(stop));
    }

    [Fact]
    public async Task SlowStartGoesOnAfterAFailedStop()
    {
        var s = await SlowStart();
        Backend.StopError = new BackendException("nope");
        Assert.False(await Drive(s.StopAsync()));
        Assert.Equal(ServerState.Starting, s.State);
        Net.Status = V1214;
        await Until(s, ServerState.Online);
    }

    [Fact]
    public async Task NoPingWhileTheContainerRunsIsNoCrash()
    {
        Net.HostUp = true;
        Net.Status = V1214;
        var s = Make();
        await s.RefreshAsync();
        Net.Status = null;
        Assert.Equal(ServerState.Online, await s.RefreshAsync());
        Assert.False(await Drive(s.WakeAsync()));
        Assert.Empty(Notes);

        Backend.Status = ServerStatus.Stopped;
        Assert.Equal(ServerState.Asleep, await s.RefreshAsync());
        Assert.Equal("server_crashed", Assert.Single(Notes).Name);
    }

    [Fact]
    public async Task StopGoesAsleep()
    {
        Net.Status = V1214;
        Backend.OnStop = () => Net.Status = null;
        var s = Make();
        Assert.True(await s.StopAsync());
        Assert.Equal([ServerState.Online, ServerState.Stopping, ServerState.Asleep], States);
        Assert.Equal(1, Backend.Stops);
    }

    [Fact]
    public async Task StopErrorBackOnline()
    {
        Net.Status = V1214;
        Backend.StopError = new BackendException("nope");
        var s = Make();
        Assert.False(await s.StopAsync());
        Assert.Equal([ServerState.Online, ServerState.Stopping, ServerState.Online], States);
    }

    [Fact]
    public async Task StopTimeoutWhileContainerRunsIsNotAsleep()
    {
        Net.HostUp = true;
        Net.Status = V1214;
        Backend.StopError = new BackendException("timed out");
        Backend.OnStop = () => Net.Status = null;
        var s = Make();
        Assert.False(await s.StopAsync());
        Assert.Equal(ServerState.Online, s.State);
    }

    [Fact]
    public async Task StopTimeoutWhenContainerIsGoneIsAsleep()
    {
        Net.Status = V1214;
        Backend.StopError = new BackendException("timed out");
        Backend.OnStop = () =>
        {
            Net.Status = null;
            Backend.Status = ServerStatus.Stopped;
        };
        var s = Make();
        Assert.False(await s.StopAsync());
        Assert.Equal(ServerState.Asleep, s.State);
    }

    [Fact]
    public async Task RestartRightAfterBootIsNoCooldown()
    {
        var s = Make();
        Assert.True(await Drive(s.WakeAsync()));
        Backend.OnStop = () => Net.Status = null;
        Assert.True(await s.StopAsync());
        Assert.True(await Drive(s.WakeAsync()));
        Assert.Equal(2, Backend.Starts);
    }

    [Fact]
    public async Task StopWhenNotRunningDoesNothing()
    {
        var s = Make();
        Assert.True(await s.StopAsync());
        Assert.Empty(States);
        Assert.Equal(0, Backend.Stops);
    }

    [Fact]
    public async Task RefreshFollowsStatus()
    {
        var s = Make();
        Net.Status = V1214;
        Assert.Equal(ServerState.Online, await s.RefreshAsync());
        Net.Status = null;
        Assert.Equal(ServerState.Asleep, await s.RefreshAsync());
        Assert.Equal([ServerState.Online, ServerState.Asleep], States);
    }
}
