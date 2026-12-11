using McWod.Core.Dashboard;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class BackupStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NothingYet()
    {
        var lines = BackupStatus.Lines([], null, null, null, Now);
        Assert.Equal(("Last check: never", Tone.Muted), lines[0]);
        Assert.Equal(("Last backup: none yet", Tone.Muted), lines[1]);
    }

    [Fact]
    public void OkWithSizeAndCheck()
    {
        BackupInfo[] files = [new() { SizeBytes = 5 << 20, Created = Now.AddDays(-30) }, new() { SizeBytes = 3 << 20, Created = Now }];
        var lines = BackupStatus.Lines(files, null, Now, true, Now);
        Assert.Equal(Tone.Good, lines[0].Tone);
        Assert.EndsWith(", 3M, ok", lines[1].Text);
        Assert.Equal(Tone.Good, lines[1].Tone);
    }

    [Fact]
    public void FailedShowsReason()
    {
        var lines = BackupStatus.Lines([], "disk full", Now, false, Now);
        Assert.Equal(("Last check: " + Fmt.When(Now, Now) + ", archive broken", Tone.Bad), lines[0]);
        Assert.Equal(("Last backup: none yet, failed: disk full", Tone.Bad), lines[1]);
    }
}
