using McWod.App.Settings;
using McWod.Core.Config;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.App.Settings;

public class BackupFormTests
{
    [Fact]
    public void FreshFormSendsNothing()
    {
        var f = Form();

        Assert.Empty(f.Pending());
        Assert.False(f.WaitForBackup.Changed);
        Assert.Equal("6", f.Fields.Single(x => x.Id == "interval-hours").Value);
    }

    [Fact]
    public void ChangedRowsGoOutAsBackupSetWithZerosLast()
    {
        var f = Form();
        f.Apply(new Dictionary<string, string> { ["keep-days"] = "0", ["keep-count"] = "3", ["on-sleep"] = "false", ["exclude"] = " logs,cache " });

        Assert.Equal(["backup-set keep-count 3", "backup-set on-sleep off", "backup-set exclude logs,cache", "backup-set keep-days 0"], f.Pending().Select(p => string.Join(' ', p.Words)));
        Assert.Equal(4, f.Check().Changes.Length);
    }

    [Fact]
    public void WaitForBackupIsForTheConfigAndLockedWithoutSleep()
    {
        var f = Form();
        f.Apply(new Dictionary<string, string> { ["sleep-backup"] = "false" });
        var off = Form(sleep: false);
        off.Apply(new Dictionary<string, string> { ["sleep-backup"] = "false" });

        Assert.True(f.WaitForBackup.Changed);
        Assert.Empty(f.Pending());
        Assert.False(off.WaitForBackup.Changed);
        Assert.Equal("turn auto sleep on", off.Fields.Single(x => x.Id == "sleep-backup").Lock);
    }

    [Fact]
    public void RowsHangOnTheSwitch()
    {
        var f = Form();
        f.Apply(new Dictionary<string, string> { ["enabled"] = "false" });

        Assert.All(f.Fields.Where(x => x.Id is not "enabled" and not "sleep-backup"), x => Assert.Equal("automatic backups are off", x.Lock));
        Assert.Equal("automatic backups are off", f.Check().Locks["interval-hours"]);
    }

    private static BackupForm Form(bool sleep = true) =>
        new(new BackupSettings { Enabled = true, IntervalHours = 6, KeepDays = 7, KeepCount = 0, OnSleep = true, Excludes = "logs" }, new SleepConfig { Enabled = sleep });
}
