using System.Collections.Concurrent;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Minecraft.Server;
using McWod.Power.Server;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Power.Server;

/// <summary>fake PC, backend and clock for the ServerInstance tests; PC asleep, wakes on WoL, MC answers once started.</summary>
public abstract class ServerInstanceTestBase
{
    /// <summary>Initializes a new instance of the <see cref="ServerInstanceTestBase"/> class. makes the fakes.</summary>
    protected ServerInstanceTestBase()
    {
        Net.OnWake = () => Net.HostUp = true;
        Backend.OnStart = () => Net.Status = V1214;
    }

    /// <summary>Gets version the fake server answers with.</summary>
    protected static ServerVersion V1214 { get; } = new("1.21.4", 769);

    /// <summary>Gets fake clock.</summary>
    protected FakeTimeProvider Time { get; } = new();

    /// <summary>Gets every state change in order.</summary>
    protected ConcurrentQueue<ServerState> States { get; } = new();

    /// <summary>Gets every webhook event in order.</summary>
    protected List<WebhookEvent> Notes { get; } = [];

    /// <summary>Gets server config with short timeouts.</summary>
    protected ServerConfig Cfg { get; } = new()
    {
        Timeouts = new TimeoutsConfig { Boot = 60, McReady = 30, BootCooldown = 10, BootFailureBackoff = 60, BootMaxBackoff = 900 },
    };

    /// <summary>Gets fake PC.</summary>
    private protected FakeNet Net { get; } = new();

    /// <summary>Gets fake container.</summary>
    private protected FakeBackend Backend { get; } = new();

    protected ServerInstance Make(string? cache = null)
    {
        var s = new ServerInstance(Cfg, Backend, Net, Time, NullLogger<ServerInstance>.Instance, cache);
        s.Notable += (_, e) => Notes.Add(e);
        s.StateChanged += (_, e) => States.Enqueue(e.Current);
        return s;
    }

    // container runs, Minecraft does not answer within mc_ready
    protected async Task<ServerInstance> SlowStart()
    {
        Net.HostUp = true;
        Backend.OnStart = null;
        var s = Make();
        var t0 = Time.GetUtcNow();
        Assert.False(await Drive(s.WakeAsync("Gronkh")));
        Assert.True(Time.GetUtcNow() - t0 >= TimeSpan.FromSeconds(30));
        Assert.Equal(ServerState.Starting, s.State);
        return s;
    }

    protected async Task Started()
    {
        for (var i = 0; Backend.Starts == 0 && i < 5000; i++)
        {
            await Task.Delay(1);
        }

        Assert.Equal(1, Backend.Starts);
    }

    protected async Task Until(ServerInstance s, ServerState state)
    {
        for (var i = 0; s.State != state && i < 5000; i++)
        {
            await Task.Delay(1);
            Time.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.Equal(state, s.State);

        // the webhook event comes right after the state
        for (var i = 0; Notes[^1].Name == "wake_started" && i < 1000; i++)
        {
            await Task.Delay(1);
        }
    }

    // fake clock only moves when told, so push it until the wake is done
    protected async Task<T> Drive<T>(Task<T> task)
    {
        for (var i = 0; !task.IsCompleted && i < 5000; i++)
        {
            await Task.Delay(1);
            Time.Advance(TimeSpan.FromSeconds(1));
        }

        return await task;
    }
}
