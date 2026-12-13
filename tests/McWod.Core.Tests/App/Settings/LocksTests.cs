using McWod.App.Control;
using McWod.App.Settings;

namespace McWod.Core.Tests.App.Settings;

public class LocksTests
{
    [Theory]
    [InlineData("asleep", null)]
    [InlineData(null, null)]
    [InlineData("online", "only while the server is asleep")]
    [InlineData("starting", "only while the server is asleep")]
    public void AsleepOnlyWhenStopped(string? state, string? reason) =>
        Assert.Equal(reason, Locks.Asleep(new StatusReply { State = state }));

    [Theory]
    [InlineData("online", null)]
    [InlineData("asleep", "only while the server is running")]
    [InlineData("waking", "only while the server is running")]
    public void OnlineOnlyWhenRunning(string state, string? reason) =>
        Assert.Equal(reason, Locks.Online(new StatusReply { State = state }));

    [Theory]
    [InlineData("online", null)]
    [InlineData("starting", null)]
    [InlineData("asleep", "only while the server is running")]
    public void StopWhileRunningOrStarting(string state, string? reason) =>
        Assert.Equal(reason, Locks.Stop(new StatusReply { State = state }));

    [Theory]
    [InlineData(true, "the server PC is asleep")]
    [InlineData(null, null)]
    public void PcAwakeOnlyLocksASuspendedPc(bool? pcAsleep, string? reason) =>
        Assert.Equal(reason, Locks.PcAwake(new StatusReply { State = "asleep", PcAsleep = pcAsleep }));

    [Theory]
    [InlineData(true, null)]
    [InlineData(null, "needs systemd or a container")]
    public void SupervisedNeedsSomeoneToStartAgain(bool? can, string? reason)
    {
        Assert.Equal(reason, Locks.Supervised(new StatusReply { CanRestartMcwod = can }));
        Assert.Equal("McWOD is not running", Locks.Supervised(null));
    }

    [Fact]
    public void IdleWaitsForBackupThenChange()
    {
        Assert.Null(Locks.Idle(null));
        Assert.Null(Locks.Idle(new StatusReply()));
        Assert.Equal("wait for the change", Locks.Idle(new StatusReply { Busy = "Changing version..." }));
        Assert.Equal("wait for the backup", Locks.Idle(new StatusReply { BackupRunning = true, Busy = "Changing version..." }));
    }

    [Fact]
    public void CombinedLocksPickTheFirstReason()
    {
        var asleep = new StatusReply { State = "asleep" };
        var online = new StatusReply { State = "online" };
        var backup = new StatusReply { State = "asleep", BackupRunning = true };

        Assert.Null(Locks.StoppedAndIdle(asleep));
        Assert.Equal("stop the server first", Locks.StoppedAndIdle(online));
        Assert.Equal("wait for the backup", Locks.StoppedAndIdle(backup));
        var restoring = new StatusReply { State = "asleep", Restoring = true };
        Assert.Equal("wait for the restore", Locks.StoppedAndIdle(restoring));
        Assert.Equal("wait for the restore", Locks.Wake(restoring));
        Assert.Equal("only while the server is asleep", Locks.Wake(online));
        Assert.Null(Locks.Wake(backup));
        Assert.Null(Locks.BackupNow(online));
        Assert.Equal("only while the server is running", Locks.BackupNow(asleep));
        Assert.Equal("wait for the change", Locks.BackupNow(new StatusReply { State = "online", Busy = "Deleting..." }));
        Assert.Equal("after the first start", Locks.PackSwap(true, asleep));
        Assert.Null(Locks.PackAdd(false, online));
        Assert.Equal("only while the server is asleep", Locks.PackSwap(false, online));
        Assert.Equal("wait for the backup", Locks.PackAdd(false, backup));
    }

    [Fact]
    public void VersionAndBackendReasons()
    {
        Assert.Equal("not in 1.8", Locks.NotInVersion("1.8"));
        Assert.Equal("needs backend compose", Locks.NeedsCompose);
        Assert.Equal("from 1.20.5", Locks.FromProps);
        Assert.Equal("from 1.21.2", Locks.FromPause);
        Assert.Equal("removed in 1.21.2", Locks.SpawnRemoved);
        Assert.Equal("after the first start", Locks.AfterFirstStart);
    }

    [Fact]
    public void OnlyVersionReasonsCountAsMissing()
    {
        Assert.All([Locks.FromProps, Locks.FromPause, Locks.SpawnRemoved, Locks.NotInVersion("1.21.4")], r => Assert.True(Locks.ByVersion(r)));
        Assert.All([null, Locks.NeedsCompose, "wait for the backup", "turn the whitelist on"], r => Assert.False(Locks.ByVersion(r)));
    }
}
