using McWod.App.Control;
using McWod.App.Dashboard;
using McWod.Core.Config;
using McWod.Core.Dashboard;
using McWod.Notify.History;

namespace McWod.Core.Tests.App.Dashboard;

public class DashboardModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DownShowsHintNotCards()
    {
        var m = DashboardModel.Build(new DashboardSnapshot { Error = "no socket" }, Cfg(), Now);
        Assert.Equal(DashboardLayout.Down, m.Layout);
        Assert.Contains("not running", m.Head.Text, StringComparison.Ordinal);
        Assert.Contains("no socket", m.Sub!.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void SuspendedWakeIsAWarning()
    {
        var s = Snap("asleep");
        s.Status!.WakeSuspendedUntil = Now.AddMinutes(30);
        var m = DashboardModel.Build(s, Cfg(), Now);
        var w = Assert.Single(m.Warnings);
        Assert.StartsWith("⚠ Wake suspended until ", w.Text, StringComparison.Ordinal);
        Assert.Equal(Tone.Warn, w.Tone);
        Assert.Null(m.Sub);
        s.Status.WakeSuspendedUntil = Now.AddMinutes(-1);
        Assert.Empty(DashboardModel.Build(s, Cfg(), Now).Warnings);
    }

    [Fact]
    public void BackupProblemIsAWarning()
    {
        var s = Snap("asleep");
        s.Status!.BackupProblem = "no new backup for 20h";
        var w = Assert.Single(DashboardModel.Build(s, Cfg(), Now).Warnings);
        Assert.Equal("✗ Backup problem: no new backup for 20h", w.Text);
        Assert.Equal(Tone.Bad, w.Tone);
    }

    [Fact]
    public void NeitherBusyChangeNorFailureIsAWarning()
    {
        var s = Snap("asleep");
        s.Status!.Busy = "Changing version...";
        Assert.Empty(DashboardModel.Build(s, Cfg(), Now).Warnings);
        s.Status.Busy = null;
        s.Status.ChangeFailed = true;
        s.Status.ChangeResult = "version 1.21.4 not changed: boom";
        s.Status.ChangeAt = Now.AddMinutes(-5);
        Assert.Empty(DashboardModel.Build(s, Cfg(), Now).Warnings);
    }

    [Fact]
    public void DiskAndBackupProblemsGetOneLineEach()
    {
        var s = Snap("asleep");
        s.Status!.DiskProblem = "backup 3G free of 500G";
        s.Status.BackupProblem = "archive could not be written";
        var m = DashboardModel.Build(s, Cfg(), Now);
        Assert.Equal(2, m.Warnings.Count);
        Assert.Equal("⚠ Disk low: backup 3G free of 500G", m.Warnings[1].Text);
        Assert.Equal(Tone.Warn, m.Warnings[1].Tone);
    }

    [Fact]
    public void AsleepSinceLastSession()
    {
        var s = Snap("asleep") with
        {
            History = new HistorySummary
            {
                LastSession = new ServerSession { Start = Now.AddHours(-5), End = Now.AddMinutes(-221), By = "Gronkh", BootSeconds = 41, Players = new() { ["Gronkh"] = 13200, ["Dner"] = 7800, ["Rotpilz"] = 3900 } },
            },
        };
        var m = DashboardModel.Build(s, Cfg(), Now);
        Assert.Equal(DashboardLayout.Idle, m.Layout);
        Assert.Equal("○ ASLEEP  since 3h 41m", m.Head.Text);
    }

    [Fact]
    public void ScheduleLine()
    {
        var cfg = Cfg();
        cfg.Schedules = [new ScheduleConfig { Mode = "off", From = "23:00", To = "07:00" }];
        var m = DashboardModel.Build(Snap("asleep"), cfg, Now);
        Assert.Contains("off window 23:00–07:00", m.Sub!.Text, StringComparison.Ordinal);
        Assert.Null(DashboardModel.Build(Snap("asleep"), Cfg(), Now).Sub);
    }

    [Fact]
    public void FailuresAreAWarningNextToTheSchedule()
    {
        var s = Snap("asleep") with { Status = new StatusReply { Ok = true, State = "asleep", Failures = 2, CooldownSeconds = 30 } };
        var m = DashboardModel.Build(s, Cfg(), Now);
        var w = Assert.Single(m.Warnings);
        Assert.Equal(Tone.Warn, w.Tone);
        Assert.Equal("⚠ Boot failures in a row: 2, cooldown 30s", w.Text);
        Assert.Null(m.Sub);
    }

    [Fact]
    public void OnlineHeadAndSub()
    {
        var s = Snap("online", "Gronkh", "Rotpilz") with
        {
            History = new HistorySummary { LastSession = new ServerSession { Start = Now.AddMinutes(-72), By = "Gronkh" } },
        };
        var m = DashboardModel.Build(s, Cfg(), Now);
        Assert.Equal(DashboardLayout.Online, m.Layout);
        Assert.Equal("● ONLINE  1h 12m · woken by Gronkh", m.Head.Text);
        Assert.Equal("auto sleep waits while players are on", m.Sub!.Text);
    }

    [Fact]
    public void JoinOfGivesTheLatestJoin()
    {
        LogEntry[] events =
        [
            new() { Time = Now.AddMinutes(-72), Event = "player_join", Player = "Gronkh", Text = "Gronkh joined" },
            new() { Time = Now.AddMinutes(-5), Event = "player_first_join", Player = "Rotpilz", Text = "Rotpilz joined for the first time" },
        ];
        Assert.Equal("player_first_join", DashboardModel.JoinOf(events, "Rotpilz")!.Event);
        Assert.Null(DashboardModel.JoinOf(events, "Notch"));
    }

    private static ServerConfig Cfg() => new() { Name = "pc", Mac = "AA:BB:CC:DD:EE:FF" };

    private static DashboardSnapshot Snap(string state, params string[] players) => new()
    {
        Connected = true,
        Status = new StatusReply { Ok = true, State = state, Players = players },
        History = new HistorySummary(),
    };
}
