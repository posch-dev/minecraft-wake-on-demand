using McWod.Core;
using McWod.Power.Server;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Power.Server;

/// <summary>webhook events of wakes, stops and crashes.</summary>
public sealed class ServerWebhookTests : ServerInstanceTestBase
{
    [Fact]
    public async Task WebhookEventsOfAWake()
    {
        var s = Make();
        Assert.True(await Drive(s.WakeAsync("Earliboy")));
        Assert.Equal(["wake_started", "wol_sent", "server_online"], Notes.Select(n => n.Name));
        Assert.All(Notes, n => Assert.Equal("Earliboy", n.Who));
        Assert.NotNull(Notes[^1].Duration);
    }

    [Theory]
    [InlineData(0, "PC did not respond")]
    [InlineData(2, "container did not start")]
    [InlineData(3, "SSH not reachable")]
    public async Task WebhookWakeFailedReason(int how, string reason)
    {
        Net.HostUp = how != 0;
        Net.OnWake = null;
        Backend.OnStart = null;
        Backend.StartError = how switch
        {
            2 => new BackendException("nope"),
            3 => new BackendException("ssh", new SshFailedException("down")),
            _ => null,
        };
        var s = Make();
        Assert.False(await Drive(s.WakeAsync()));
        Assert.Equal(how == 0 ? ["wake_started", "wol_sent", "wake_failed"] : ["wake_started", "wake_failed"], Notes.Select(n => n.Name));
        Assert.Equal(reason, Notes[^1].Reason);
        Assert.NotNull(Notes[^1].Duration);
    }

    [Fact]
    public async Task StartThatLostItsSshIsSeenWhenItComesUpLater()
    {
        Net.HostUp = true;
        Backend.OnStart = null;
        Backend.StartError = new BackendException("ssh", new SshFailedException("timed out"));
        var s = Make();
        Assert.False(await Drive(s.WakeAsync()));
        Assert.Equal(ServerState.Asleep, s.State);

        Net.Status = V1214;
        for (var i = 0; i < 200 && s.State != ServerState.Online; i++)
        {
            Time.Advance(TimeSpan.FromSeconds(2));
            await Task.Delay(10);
        }

        Assert.Equal(ServerState.Online, s.State);
    }

    [Fact]
    public async Task CooldownRefusalIsNoWebhookEvent()
    {
        Cfg.Timeouts.Boot = 2;
        Net.OnWake = null;
        var s = Make();
        Assert.False(await Drive(s.WakeAsync()));
        Notes.Clear();
        Assert.False(await Drive(s.WakeAsync()));
        Assert.Empty(Notes);
    }

    [Theory]
    [InlineData(StopCause.Idle, "server_sleeping", null)]
    [InlineData(StopCause.Schedule, "server_stopped", "schedule")]
    [InlineData(StopCause.Manual, "server_stopped", null)]
    public async Task WebhookStopEvents(StopCause cause, string name, string? who)
    {
        Net.Status = V1214;
        Backend.OnStop = () => Net.Status = null;
        var s = Make();
        await s.RefreshAsync();
        Time.Advance(TimeSpan.FromMinutes(90));
        Assert.True(await s.StopAsync(cause));
        var n = Assert.Single(Notes);
        Assert.Equal(name, n.Name);
        Assert.Equal(who, n.Who);
        Assert.Equal(TimeSpan.FromMinutes(90), n.Duration);
    }

    [Fact]
    public async Task WebhookCrashWhenOnlineVanishes()
    {
        Net.Status = V1214;
        var s = Make();
        await s.RefreshAsync();
        Time.Advance(TimeSpan.FromMinutes(5));
        Net.Status = null;
        await s.RefreshAsync();
        var n = Assert.Single(Notes);
        Assert.Equal("server_crashed", n.Name);
        Assert.Equal(TimeSpan.FromMinutes(5), n.Duration);
    }
}
