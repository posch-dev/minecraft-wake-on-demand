using McWod.App.Look;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Core.Tests.App.Control;
using McWod.Core.Tests.Look;
using McWod.Core.Tests.Power.Server;
using McWod.Minecraft.Server;
using McWod.Notify.History;
using McWod.Power.Server;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.App.Look;

public sealed class MotdSourceTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-motd").FullName;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeNet _net = new() { Status = new ServerVersion("Paper 1.21.10", 773) };
    private readonly MotdRcon _rcon = new();
    private readonly ControlServerFakeSsh _ssh = new();
    private readonly ServerInstance _server;
    private readonly PlayerTracker _players;
    private readonly ServerAdmin _admin;
    private readonly HistoryStore _history;
    private MotdSource _source;

    public MotdSourceTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Local);
        _server = new ServerInstance(new ServerConfig(), _rcon, _net, _time, NullLogger<ServerInstance>.Instance);
        _players = new PlayerTracker(_server, _rcon, _time, NullLogger<PlayerTracker>.Instance);
        _admin = new ServerAdmin(_ssh, _rcon, time: _time);
        _history = new HistoryStore(null, _time, NullLogger<HistoryStore>.Instance);
        _source = Source();
        World("survival");
        _ssh.Answers["worlds"] = new SshResult(0, "world survival 2097152 1 *\nworld skyblock 1024 1\n");
        _rcon.Answers["tps"] = "TPS from last 1m, 5m, 15m: 19.5, 20.0, 20.0";
        _rcon.Answers["time query day"] = "The time is 12\n";
        _rcon.Answers["gamerule pvp"] = "Gamerule pvp is currently set to: false\n";
        _rcon.Answers["seed"] = "Seed: [-42]\n";
    }

    private string Path => System.IO.Path.Combine(_dir, "motd-values.json");

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task MaxPlayersComesFromTheServerPropertiesOnceRead()
    {
        Assert.Equal(10, _server.MaxPlayers); // never read: config fallback
        await _server.RefreshAsync();
        await _source.PollAsync(default);
        Assert.Equal(20, _server.MaxPlayers);
        _server.KnownMax = null;
        _source = Source(); // restart: remembered from the saved values
        Assert.Equal(20, _server.MaxPlayers);
    }

    [Fact]
    public async Task ReadsTheRunningServer()
    {
        await _server.RefreshAsync();
        await _source.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(5));

        var v = _source.Values();

        Assert.Equal(("survival", "Hard", "Survival", "off", "off"), (v["world"], v["difficulty"], v["gamemode"], v["hardcore"], v["pvp"]));
        Assert.Equal(("12", "-42", "2G", "19.5"), (v["day"], v["seed"], v["world_size"], v["tps"]));
        Assert.Equal(("1.21.10", "Paper", "online", "5m"), (v["version"], v["type"], v["state"], v["uptime"]));
    }

    [Theory]
    [InlineData("online-mode=false\n", false)]
    [InlineData("online-mode=true\n", true)]
    [InlineData("", true)]
    public async Task UnknownOnlineModeIsReadOnceElseChecked(string line, bool expected)
    {
        _ssh.Answers["props-get"] = new SshResult(0, _ssh.Answers["props-get"].Output + line);

        Assert.Equal(expected, await _source.OnlineModeAsync(default));
    }

    [Fact]
    public async Task OnlineModeFromTheSavedValuesAfterRestart()
    {
        _ssh.Answers["props-get"] = new SshResult(0, _ssh.Answers["props-get"].Output + "online-mode=false\n");
        await _source.OnlineModeAsync(default);
        _source = Source();
        _ssh.Answers["props-get"] = new SshResult(1, string.Empty);

        Assert.False(await _source.OnlineModeAsync(default));
    }

    [Fact]
    public async Task UnreachableAndUnknownOnlineModeIsChecked()
    {
        _ssh.Answers["props-get"] = new SshResult(1, string.Empty);

        Assert.True(await _source.OnlineModeAsync(default));
    }

    [Fact]
    public async Task AsleepShowsTheLastValuesWithoutAskingAnyone()
    {
        await OnlineThenAsleepAsync();
        var (ssh, rcon) = (_ssh.Sent.Count, _rcon.Asked);

        // McWOD restarted, the PC still sleeps
        _source = Source();
        await _source.PollAsync(default);
        var v = _source.Values();

        Assert.Equal(("survival", "12", "-42", "19.5", "asleep"), (v["world"], v["day"], v["seed"], v["tps"], v["state"]));
        Assert.Equal((ssh, rcon), (_ssh.Sent.Count, _rcon.Asked));
    }

    [Fact]
    public async Task WorldSwitchWhileStoppedShowsTheNewWorldAtOnce()
    {
        await OnlineThenAsleepAsync();
        World("skyblock");
        await _admin.ChangeAsync("world-select", ["skyblock"]);

        var v = _source.Values();

        Assert.Equal(("skyblock", "1M", "unknown", "unknown"), (v["world"], v["world_size"], v["seed"], v["day"]));
    }

    [Fact]
    public async Task AWorldMadeAgainDoesNotKeepTheOldSeed()
    {
        await OnlineThenAsleepAsync();
        _ssh.Answers["worlds"] = new SshResult(0, "world survival 0 0 * new\n");
        await _admin.ChangeAsync("world-create", ["survival"]);

        Assert.Equal("unknown", _source.Values()["seed"]);
    }

    [Fact]
    public async Task ComingOnlineReadsAtOnce()
    {
        await _server.RefreshAsync();

        Assert.Equal("12", _source.Values()["day"]);
    }

    [Fact]
    public async Task DaysComeFromTheTimelineSince26()
    {
        _net.Status = new ServerVersion("26.3", 777);
        _rcon.Answers["time query minecraft:day repetition"] = "Timeline minecraft:day has passed 7 repetition(s)";
        await _server.RefreshAsync();
        await _source.PollAsync(default);

        Assert.Equal("7", _source.Values()["day"]);
    }

    [Fact]
    public async Task AFailedReadIsTriedAgainOnTheNextPoll()
    {
        _ssh.Answers["props-get"] = new SshResult(1, "mcwod: no data dir");
        await _server.RefreshAsync();
        Assert.Equal("the world", _source.Values()["world"]);

        World("survival");
        await _source.PollAsync(default);
        Assert.Equal("survival", _source.Values()["world"]);
    }

    [Fact]
    public async Task PlayersCountOnlyWhileOnline()
    {
        _rcon.Answers["minecraft:list"] = "There are 2 of a max of 20 players online: Gronkh, Paluten";
        await _server.RefreshAsync();
        await _players.PollAsync(default);
        var on = _source.Values();
        _net.Status = null;
        await _server.RefreshAsync();
        var off = _source.Values();

        Assert.Equal(("2", "Gronkh, Paluten", "20"), (on["players"], on["player_names"], on["max_players"]));
        Assert.Equal(("0", "nobody", "20"), (off["players"], off["player_names"], off["max_players"]));
    }

    [Fact]
    public async Task TheWakerShowsWhileTheServerStillStarts()
    {
        string? shown = null;
        _history.Record(new WebhookEvent { Name = "server_online", Who = "Dner", Time = _time.GetUtcNow() });
        Assert.Equal("Dner", _source.Values()["woken_by"]);
        _net.Status = null;
        _net.HostUp = true;
        _server.StateChanged += (_, e) =>
        {
            if (e.Current == ServerState.Starting)
            {
                shown = _source.Values()["woken_by"];
                _net.Status = new ServerVersion("1.21.10", 773);
            }
        };
        await _server.WakeAsync("Gronkh");

        Assert.Equal("Gronkh", shown);
    }

    [Fact]
    public async Task LastBackupComesFromTheListAndFromAFreshOne()
    {
        _ssh.Answers["backup-get"] = new SshResult(0, "setting enabled on\nbackup server-20261120-030000.tar.gz 10 " + _time.GetUtcNow().AddHours(-1).ToUnixTimeSeconds() + "\n");
        await _server.RefreshAsync();
        Assert.Equal(_time.GetLocalNow().AddHours(-1).ToString("HH:mm", null), _source.Values()["last_backup"]);

        _time.Advance(TimeSpan.FromMinutes(20));
        _admin.Backups.Report("backup_done");
        Assert.Equal(_time.GetLocalNow().ToString("HH:mm", null), _source.Values()["last_backup"]);
    }

    [Fact]
    public void PlannedTimesSkipTheWindowRunningNow()
    {
        var now = _time.GetLocalNow();
        _server.Config.Schedules.Add(new ScheduleConfig { Mode = "on", From = now.AddHours(-1).ToString("HH:mm", null), To = now.AddHours(1).ToString("HH:mm", null) });

        var v = _source.Values();

        Assert.Equal(now.AddHours(23).ToString("ddd HH:mm", System.Globalization.CultureInfo.InvariantCulture), v["next_start"]);
        Assert.Equal("not planned", v["next_stop"]);
    }

    [Theory]
    [InlineData("{ nope")]
    [InlineData("null")]
    [InlineData("{\"props\":null}")]
    public void ABrokenFileStartsEmpty(string text)
    {
        File.WriteAllText(Path, text);

        Assert.Equal("the world", Source().Values()["world"]);
    }

    private MotdSource Source() => new(_server, _players, _admin, _history, Path, _time, NullLogger<MotdSource>.Instance);

    private void World(string name) => _ssh.Answers["props-get"] = new SshResult(0, $"difficulty=hard\ngamemode=survival\nhardcore=false\npvp=true\nlevel-name={name}\nmax-players=20\nenv.TYPE=PAPER\n");

    private async Task OnlineThenAsleepAsync()
    {
        await _server.RefreshAsync();
        await _source.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(90));
        _net.Status = null;
        await _server.RefreshAsync();
    }
}
