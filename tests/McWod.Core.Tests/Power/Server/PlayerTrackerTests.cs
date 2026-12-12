using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Tests;
using McWod.Minecraft.Server;
using McWod.Power.Server;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Power.Server;

public sealed class PlayerTrackerTests
{
    private readonly FakeNet _net = new() { Status = new ServerVersion("1.21.4", 769) };
    private readonly FakeBackend _backend = new();
    private readonly List<string> _events = [];
    private readonly FakeTimeProvider _time = new();
    private readonly ServerInstance _server;
    private readonly PlayerTracker _tracker;
    private string _reply = string.Empty;

    public PlayerTrackerTests()
    {
        var cfg = new ServerConfig { Motd = new MotdConfig { MaxPlayers = 2 } };
        _server = new ServerInstance(cfg, _backend, _net, _time, new ListLogger<ServerInstance>());
        _backend.OnRcon = () => _reply;
        _tracker = new PlayerTracker(_server, _backend, _time, new ListLogger<PlayerTracker>());
        _tracker.PlayerJoined += (_, e) => _events.Add("+" + e.Name);
        _tracker.PlayerLeft += (_, e) => _events.Add("-" + e.Name);
        _tracker.ServerEmpty += (_, _) => _events.Add("empty");
        _tracker.ServerFull += (_, _) => _events.Add("full");
    }

    [Fact]
    public async Task OfflineNoPoll()
    {
        _reply = "There are 1/2 players online:\nLPmitKev";
        await _tracker.PollAsync(default);
        Assert.Empty(_events);
        Assert.Empty(_tracker.Players);
    }

    [Fact]
    public async Task JoinLeaveEmptyFull()
    {
        await _server.RefreshAsync();
        await Poll("There are 0 of a max of 2 players online:");
        await Poll("There are 0 of a max of 2 players online:");
        await Poll("There are 1 of a max of 2 players online: LPmitKev");
        await Poll("There are 2 of a max of 2 players online: LPmitKev, Kedos");
        await Poll("There are 2 of a max of 2 players online: LPmitKev, Kedos");
        await Poll("There are 1 of a max of 2 players online: Kedos");
        await Poll("There are 0 of a max of 2 players online:");
        Assert.Equal(["empty", "+LPmitKev", "+Kedos", "full", "-LPmitKev", "-Kedos", "empty"], _events);
    }

    [Fact]
    public async Task ForwardedLoginRaisesLoginSeenOnly()
    {
        await _server.RefreshAsync();
        _tracker.LoginSeen += (_, _) => _events.Add("login");
        await Poll("There are 0 of a max of 2 players online:");

        _tracker.NoteLogin();
        await Poll("There are 0 of a max of 2 players online:");
        Assert.Equal(["empty", "login"], _events);
    }

    [Fact]
    public async Task EndedConnectionShowsTheLeaveAtTheNextTickEvenAfterALongVisit()
    {
        await _server.RefreshAsync();
        _tracker.LoginSeen += (_, _) => _events.Add("login");
        _reply = "There are 1 of a max of 2 players online: Dner";
        await _tracker.TickAsync(default);
        _reply = "There are 0 of a max of 2 players online:";
        _time.Advance(TimeSpan.FromSeconds(2));
        await _tracker.TickAsync(default);
        Assert.Equal(["+Dner"], _events);

        _tracker.PollSoon();
        await _tracker.TickAsync(default);
        Assert.Equal(["+Dner", "-Dner", "empty"], _events);
    }

    [Fact]
    public async Task ListIsCurrentWhileEventsFire()
    {
        var counts = new List<int>();
        _tracker.PlayerJoined += (_, _) => counts.Add(_tracker.Players.Count);
        _tracker.PlayerLeft += (_, _) => counts.Add(_tracker.Players.Count);
        await _server.RefreshAsync();
        await Poll("There are 2 of a max of 2 players online: LPmitKev, Kedos");
        await Poll("There are 1 of a max of 2 players online: Kedos");
        Assert.Equal([2, 2, 1], counts);
    }

    [Fact]
    public async Task PollSendsNamespacedList()
    {
        await _server.RefreshAsync();
        await Poll("There are 0 of a max of 2 players online:");
        Assert.Equal(["minecraft:list"], _backend.RconCommands);
    }

    [Fact]
    public async Task FallsBackToPlainListAndKeepsIt()
    {
        _backend.OnRcon = () => _backend.RconCommands[^1] == "list" ? "There are 1 of a max of 2 players online: LPmitKev" : "Unknown or incomplete command";
        await _server.RefreshAsync();
        await _tracker.PollAsync(default);
        await _tracker.PollAsync(default);
        Assert.Equal(["minecraft:list", "list", "list"], _backend.RconCommands);
        Assert.Equal(["LPmitKev"], _tracker.Players);
    }

    [Fact]
    public async Task RconErrorAndGarbageKeepState()
    {
        await _server.RefreshAsync();
        await Poll("There are 1 of a max of 2 players online: LPmitKev");
        _backend.RconError = new BackendException("boom");
        await _tracker.PollAsync(default);
        _backend.RconError = null;
        await Poll("what?");
        Assert.Equal(["+LPmitKev"], _events);
        Assert.Equal(["LPmitKev"], _tracker.Players);
    }

    [Fact]
    public async Task FailedQueryOfADeadContainerReadsAsAsleep()
    {
        await _server.RefreshAsync();
        Assert.Equal(ServerState.Online, _server.State);
        _net.Status = null;
        _net.HostUp = false;
        _backend.RconError = new BackendException("boom");
        await _tracker.PollAsync(default);
        Assert.Equal(ServerState.Asleep, _server.State);
    }

    private Task Poll(string reply)
    {
        _reply = reply;
        return _tracker.PollAsync(default);
    }
}
