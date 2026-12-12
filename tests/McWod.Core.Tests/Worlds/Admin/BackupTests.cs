using McWod.Core;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Worlds.Admin;

public class BackupTests
{
    // old wrappers still send a compression line, must be ignored
    private const string Reply = "setting enabled on\nsetting interval-hours 12\nsetting keep-days 0\nsetting keep-count 5\nsetting only-if-played off\nsetting on-sleep on\nsetting exclude logs,cache\nsetting compression zstd\n"
        + "backup server-20260102-120000.tar.gz 2048 1767355200\nbackup server-20260101-120000.tar.gz 1024 1767268800\nbackup server-20251231-120000.tar.gz 1024 1767182400\nbackup junk.tar.gz 1 1\n";

    [Fact]
    public async Task ReadsSettingsAndFilesOldestFirst()
    {
        var fake = new FakeSshRunner(Reply);
        var o = await new ServerAdmin(fake, new FakeBackend()).Backups.ListAsync();
        Assert.Equal(["backup-get"], fake.Sent);
        Assert.True(o.Settings.Enabled);
        Assert.Equal(12, o.Settings.IntervalHours);
        Assert.Equal(0, o.Settings.KeepDays);
        Assert.Equal(5, o.Settings.KeepCount);
        Assert.False(o.Settings.OnlyIfPlayed);
        Assert.True(o.Settings.OnSleep);
        Assert.Equal("logs,cache", o.Settings.Excludes);
        Assert.Equal(["server-20251231-120000.tar.gz", "server-20260101-120000.tar.gz", "server-20260102-120000.tar.gz"], o.Backups.Select(b => b.File));
        Assert.Equal("server", o.Backups[0].World);
        Assert.Equal(1024 * 1024, o.Backups[0].SizeBytes);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1767355200), o.Last);
    }

    [Fact]
    public void NoBackupsNoLast() =>
        Assert.Null(BackupOverview.Parse("setting enabled off\n").Last);

    [Fact]
    public async Task SetGoesThroughChange()
    {
        var fake = new FakeSshRunner("backup interval-hours 12");
        Assert.Equal("backup interval-hours 12", await new ServerAdmin(fake, new FakeBackend()).ChangeAsync("backup-set", ["interval-hours", "12"]));
        Assert.Equal(["backup-set interval-hours 12"], fake.Sent);
    }

    [Fact]
    public async Task NowAndBeforeSleepSendModes()
    {
        var fake = new FakeSshRunner("backup done");
        var admin = new ServerAdmin(fake, new FakeBackend());
        await admin.Backups.NowAsync();
        await admin.Backups.LastRun;
        await admin.Backups.AfterStopAsync();
        Assert.Equal(["backup-now now", "backup-now sleep"], fake.Sent);
    }

    [Fact]
    public async Task WrapperRefusalIsBackendException()
    {
        var admin = new ServerAdmin(new FakeSshRunner("mcwod: server is not running", 1), new FakeBackend());
        var e = await Assert.ThrowsAsync<BackendException>(() => admin.Backups.NowAsync());
        Assert.Equal("server is not running", e.Message);
    }

    [Fact]
    public async Task NowPollsStatusUntilDone()
    {
        var fake = new FakeSshRunner();
        fake.Script.Enqueue(() => new SshResult(0, "backup started"));
        fake.Script.Enqueue(() => new SshResult(0, "backup running"));
        fake.Script.Enqueue(() => throw new SshFailedException("link down"));
        fake.Script.Enqueue(() => new SshResult(0, "backup done"));
        var time = new FakeTimeProvider();
        var admin = new ServerAdmin(fake, new FakeBackend(), time: time);
        await admin.Backups.NowAsync();
        var run = admin.Backups.LastRun;
        while (!run.IsCompleted)
        {
            time.Advance(TimeSpan.FromSeconds(5));
            await Task.Yield();
        }

        await run;
        Assert.Equal(["backup-now now", "backup-status", "backup-status", "backup-status"], fake.Sent);
    }

    [Fact]
    public async Task NowReturnsAfterTheStartWhileTheBackupGoesOn()
    {
        var fake = new FakeSshRunner();
        fake.Script.Enqueue(() => new SshResult(0, "backup started"));
        var time = new FakeTimeProvider();
        var admin = new ServerAdmin(fake, new FakeBackend(), time: time);
        Assert.Equal("backup started", await admin.Backups.NowAsync());
        Assert.True(admin.Backups.IsRunning);
        Assert.False(admin.Backups.LastRun.IsCompleted);
        fake.Script.Enqueue(() => new SshResult(0, "backup done"));
        while (!admin.Backups.LastRun.IsCompleted)
        {
            time.Advance(TimeSpan.FromSeconds(5));
            await Task.Yield();
        }

        Assert.False(admin.Backups.IsRunning);
    }

    [Fact]
    public async Task BackupRunsFlagStaysUpWhileItRuns()
    {
        var fake = new FakeSshRunner();
        fake.Script.Enqueue(() => new SshResult(0, "backup started"));
        fake.Script.Enqueue(() => new SshResult(0, "backup done"));
        var time = new FakeTimeProvider();
        var admin = new ServerAdmin(fake, new FakeBackend(), time: time);
        Assert.False(admin.Backups.IsRunning);
        await admin.Backups.NowAsync();
        var run = admin.Backups.LastRun;
        Assert.True(admin.Backups.IsRunning);
        while (!run.IsCompleted)
        {
            time.Advance(TimeSpan.FromSeconds(5));
            await Task.Yield();
        }

        await run;
        Assert.False(admin.Backups.IsRunning);
    }

    [Fact]
    public async Task DeadBackupEndsTheWait()
    {
        var fake = new FakeSshRunner();
        fake.Script.Enqueue(() => new SshResult(0, "backup started"));
        fake.Script.Enqueue(() => new SshResult(1, "mcwod: no backup running"));
        var time = new FakeTimeProvider();
        var run = new ServerAdmin(fake, new FakeBackend(), time: time).Backups.AfterStopAsync();
        while (!run.IsCompleted)
        {
            time.Advance(TimeSpan.FromSeconds(5));
            await Task.Yield();
        }

        var e = await Assert.ThrowsAsync<BackendException>(() => run);
        Assert.Equal("no backup running", e.Message);
    }

    [Fact]
    public async Task FailedBackupReportsAndSetsHealth()
    {
        var fake = new FakeSshRunner();
        fake.Script.Enqueue(() => new SshResult(0, "backup started"));
        fake.Script.Enqueue(() => new SshResult(1, "mcwod: backup failed"));
        var time = new FakeTimeProvider();
        var admin = new ServerAdmin(fake, new FakeBackend(), time: time);
        var seen = new List<string?>();
        admin.Notable += (_, e) => seen.Add($"{e.Name}:{e.Reason}");
        await admin.Backups.NowAsync();
        var run = admin.Backups.LastRun;
        while (!run.IsCompleted)
        {
            time.Advance(TimeSpan.FromSeconds(5));
            await Task.Yield();
        }

        await Assert.ThrowsAsync<BackendException>(() => run);
        Assert.Equal(["backup_started:", "backup_failed:"], seen);
        Assert.Equal("backup failed", admin.Backups.Health.Problem);
    }

    [Fact]
    public async Task BackupThatNeverStartsReportsAndSetsHealth()
    {
        var admin = new ServerAdmin(new FakeSshRunner("mcwod: backup could not start", 1), new FakeBackend());
        var seen = new List<string?>();
        admin.Notable += (_, e) => seen.Add($"{e.Name}:{e.Reason}");
        await Assert.ThrowsAsync<BackendException>(() => admin.Backups.NowAsync());
        await Assert.ThrowsAsync<BackendException>(() => admin.Backups.AfterStopAsync());
        Assert.Equal(["backup_failed:backup could not start", "backup_failed:backup could not start"], seen);
        Assert.Equal("backup could not start", admin.Backups.Health.Problem);
    }

    [Fact]
    public async Task DoneClearsHealthAndReports()
    {
        var admin = new ServerAdmin(new FakeSshRunner("backup done"), new FakeBackend());
        admin.Backups.Report("backup_failed", "x");
        var seen = new List<string>();
        admin.Notable += (_, e) => seen.Add(e.Name);
        await admin.Backups.NowAsync();
        await admin.Backups.LastRun;
        Assert.Equal(["backup_done"], seen);
        Assert.Null(admin.Backups.Health.Problem);
    }

    [Fact]
    public async Task CheckOkRemembersFileAndTime()
    {
        var admin = new ServerAdmin(new FakeSshRunner("backup ok server-20260101-120000.tar.gz\n"), new FakeBackend());
        var seen = new List<string>();
        admin.Notable += (_, e) => seen.Add(e.Name);
        await admin.Backups.CheckAsync();
        Assert.Equal("server-20260101-120000.tar.gz", admin.Backups.Health.CheckedFile);
        Assert.True(admin.Backups.Health.CheckOk);
        Assert.NotNull(admin.Backups.Health.CheckedAt);
        Assert.Empty(seen);
    }

    [Fact]
    public async Task BrokenArchiveIsReported()
    {
        var admin = new ServerAdmin(new FakeSshRunner("mcwod: backup check failed server-20260101-120000.tar.gz", 1), new FakeBackend());
        var seen = new List<string?>();
        admin.Notable += (_, e) => seen.Add($"{e.Name}:{e.Reason}");
        await Assert.ThrowsAsync<BackendException>(() => admin.Backups.CheckAsync());
        Assert.Equal(["backup_failed:newest backup is broken"], seen);
        Assert.False(admin.Backups.Health.CheckOk);
        Assert.Equal("server-20260101-120000.tar.gz", admin.Backups.Health.CheckedFile);
    }

    [Fact]
    public async Task SshTroubleDuringCheckIsNotABackupFailure()
    {
        var fake = new FakeSshRunner();
        fake.Script.Enqueue(() => throw new SshFailedException("link down"));
        var admin = new ServerAdmin(fake, new FakeBackend());
        var seen = new List<string>();
        admin.Notable += (_, e) => seen.Add(e.Name);
        await Assert.ThrowsAsync<BackendException>(() => admin.Backups.CheckAsync());
        Assert.Empty(seen);
        Assert.Null(admin.Backups.Health.CheckedAt);
    }

    [Fact]
    public async Task NoBackupNeededSaysNothing()
    {
        var admin = new ServerAdmin(new FakeSshRunner("no backup needed"), new FakeBackend());
        var seen = new List<string>();
        admin.Notable += (_, e) => seen.Add(e.Name);
        await admin.Backups.AfterStopAsync();
        Assert.Empty(seen);
    }

    [Fact]
    public async Task NoBackupNeededDoesNotPoll()
    {
        var fake = new FakeSshRunner("no backup needed");
        await new ServerAdmin(fake, new FakeBackend()).Backups.AfterStopAsync();
        Assert.Equal(["backup-now sleep"], fake.Sent);
    }

    [Theory]
    [InlineData("set-version", "1.20.4")]
    [InlineData("set-type", "PAPER")]
    public async Task VersionAndTypeChangeRunWithoutBackup(string verb, string arg)
    {
        var fake = new FakeSshRunner("ok");
        await new ServerAdmin(fake, new FakeBackend()).ChangeAsync(verb, [arg]);
        Assert.Equal([verb + " " + arg], fake.Sent);
    }

    [Fact]
    public async Task OtherChangesSkipTheBackup()
    {
        var fake = new FakeSshRunner("ok");
        await new ServerAdmin(fake, new FakeBackend()).ChangeAsync("set-ram", ["4G"]);
        Assert.Equal(["set-ram 4G"], fake.Sent);
    }
}
