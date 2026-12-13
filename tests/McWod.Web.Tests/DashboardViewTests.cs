using McWod.App.Dashboard;
using McWod.Core.Config;
using McWod.Notify.History;
using McWod.Power.Sleep;
using Xunit;

namespace McWod.Web.Tests;

/// <summary>what the frame adds beside the model.</summary>
public sealed class DashboardViewTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void LastBackupIsTheNewestBackupDone()
    {
        var s = new DashboardSnapshot
        {
            Events = [new LogEntry { Time = Now.AddHours(-5), Event = "backup_done" }, new LogEntry { Time = Now.AddHours(-2), Event = "backup_done" }, new LogEntry { Time = Now.AddHours(-1), Event = "wake_started" }],
        };

        Assert.Equal(Now.AddHours(-2), DashboardView.Build(s, new ServerConfig(), Now).LastBackup);
    }

    [Fact]
    public void TransferFollowsTheServerProperty()
    {
        var cfg = new ServerConfig();
        Assert.False(DashboardView.Build(new DashboardSnapshot(), cfg, Now).Transfer);
        Assert.True(DashboardView.Build(new DashboardSnapshot { Props = new Dictionary<string, string> { ["accepts-transfers"] = "true" } }, cfg, Now).Transfer);
    }

    [Fact]
    public void AutoSleepFollowsTheConfig()
    {
        var cfg = new ServerConfig();
        cfg.Sleep.Enabled = false;
        Assert.False(DashboardView.Build(new DashboardSnapshot(), cfg, Now).AutoSleep);
        cfg.Sleep.Enabled = true;
        Assert.True(DashboardView.Build(new DashboardSnapshot(), cfg, Now).AutoSleep);
    }

    [Fact]
    public void LastBackupIsNullWithoutOne() => Assert.Null(DashboardView.Build(new DashboardSnapshot(), new ServerConfig(), Now).LastBackup);
}
