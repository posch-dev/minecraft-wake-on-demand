using McWod.App.Monitors;
using McWod.Core.Config;
using McWod.Core.Tests;
using McWod.Core.Tests.Power.Server;
using McWod.Minecraft.Server;
using McWod.Power.Server;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.App.Monitors;

public sealed class BackupMonitorTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 19, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Start);
    private readonly FakeBackend _backend = new();
    private readonly BackupMonitorRunner _ssh = new();
    private readonly ServerInstance _server;
    private readonly PlayerTracker _tracker;
    private readonly ServerAdmin _admin;
    private readonly BackupMonitor _monitor;
    private readonly List<string> _seen = [];
    private string _players = "There are 0 of a max of 10 players online:";

    public BackupMonitorTests()
    {
        _server = new ServerInstance(new ServerConfig(), _backend, new FakeNet { Status = new ServerVersion("1.21.4", 769) }, _time, new ListLogger<ServerInstance>());
        _backend.OnRcon = () => _players;
        _tracker = new PlayerTracker(_server, _backend, _time, new ListLogger<PlayerTracker>());
        _admin = new ServerAdmin(_ssh, _backend, time: _time);
        _admin.Notable += (_, e) => _seen.Add($"{e.Name}:{e.Reason}");
        _monitor = new BackupMonitor(_admin.Backups, _server, _tracker, _time, new ListLogger<BackupMonitor>());
    }

    [Fact]
    public async Task ReportsOnceWhenNoBackupForThreeIntervalsThenClearsOnANewOne()
    {
        await _server.RefreshAsync();
        _ssh.Set(onlyIfPlayed: false, last: Start.AddHours(-1));
        await _monitor.PollAsync(default);
        Assert.Empty(_seen);
        _time.Advance(TimeSpan.FromHours(18));
        await _monitor.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(15));
        await _monitor.PollAsync(default);
        Assert.Equal(["backup_failed:no new backup for 18h"], _seen);
        Assert.NotNull(_admin.Backups.Health.Problem);

        _time.Advance(TimeSpan.FromMinutes(1));
        _ssh.Set(onlyIfPlayed: false, last: _time.GetUtcNow());
        await _monitor.PollAsync(default);
        Assert.Null(_admin.Backups.Health.Problem);
    }

    [Fact]
    public async Task AsleepServerIsNotLookedAt()
    {
        _time.Advance(TimeSpan.FromDays(3));
        await _monitor.PollAsync(default);
        Assert.Empty(_ssh.Sent);
        Assert.Empty(_seen);
    }

    [Fact]
    public async Task OnlyIfPlayedNeedsSomeoneOnline()
    {
        await _server.RefreshAsync();
        _ssh.Set(onlyIfPlayed: true, last: Start.AddDays(-5));
        _time.Advance(TimeSpan.FromHours(30));
        await _monitor.PollAsync(default);
        Assert.Empty(_seen);
    }

    [Fact]
    public async Task OnlyIfPlayedCountsFromTheLastJoin()
    {
        await _server.RefreshAsync();
        _ssh.Set(onlyIfPlayed: true, last: Start.AddDays(-5));
        _time.Advance(TimeSpan.FromHours(30));
        _players = "There are 1 of a max of 10 players online: Notch";
        await _tracker.PollAsync(default);
        await _monitor.PollAsync(default);
        Assert.Empty(_seen);
        _time.Advance(TimeSpan.FromHours(19));
        await _monitor.PollAsync(default);
        Assert.Single(_seen);
    }

    [Fact]
    public async Task ChecksTheNewestArchiveWeeklyAndOnlyOnce()
    {
        await _server.RefreshAsync();
        _ssh.Set(onlyIfPlayed: false, last: Start);
        await _monitor.PollAsync(default);
        await _monitor.PollAsync(default);
        Assert.Equal(1, _ssh.Sent.Count(c => c == "backup-check"));
        _time.Advance(TimeSpan.FromDays(8));
        _ssh.Set(onlyIfPlayed: false, last: _time.GetUtcNow());
        await _monitor.PollAsync(default);
        Assert.Equal(1, _ssh.Sent.Count(c => c == "backup-check"));
        _ssh.Set(onlyIfPlayed: false, last: _time.GetUtcNow(), file: "server-20260202-120000.tar.gz");
        await _monitor.PollAsync(default);
        Assert.Equal(2, _ssh.Sent.Count(c => c == "backup-check"));
    }

    [Fact]
    public async Task BrokenArchiveReportsOnceAndIsNotTestedAgain()
    {
        await _server.RefreshAsync();
        _ssh.Set(onlyIfPlayed: false, last: Start);
        _ssh.CheckReply = new SshResult(1, "mcwod: backup check failed server-20260101-120000.tar.gz");
        await _monitor.PollAsync(default);
        _time.Advance(TimeSpan.FromDays(8));
        _ssh.Set(onlyIfPlayed: false, last: _time.GetUtcNow());
        await _monitor.PollAsync(default);
        Assert.Equal(["backup_failed:newest backup is broken"], _seen);
        Assert.Equal(1, _ssh.Sent.Count(c => c == "backup-check"));
    }

    private async Task Poll()
    {
        var run = _monitor.PollAsync(default);
        while (!run.IsCompleted)
        {
            _time.Advance(TimeSpan.FromSeconds(5));
            await Task.Yield();
        }

        await run;
    }
}
