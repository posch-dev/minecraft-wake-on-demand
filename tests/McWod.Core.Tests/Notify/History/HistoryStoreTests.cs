using McWod.Core.Events;
using McWod.Core.History;
using McWod.Notify.History;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Notify.History;

public sealed class HistoryStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-history").FullName;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero));

    private string Path => System.IO.Path.Combine(_dir, "history.json");

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void SessionWithPlayers()
    {
        var h = Store();
        Ev(h, "wake_started", who: "LPmitKev");
        Step(41);
        Ev(h, "server_online", who: "LPmitKev", duration: TimeSpan.FromSeconds(41));
        Ev(h, "player_first_join", "LPmitKev");
        Step(600);
        Ev(h, "player_join", "rewinside");
        Step(1200);
        Ev(h, "player_leave", "rewinside");
        Step(600);
        Ev(h, "server_sleeping");

        var s = h.Summary();
        Assert.Equal("LPmitKev", s.LastSession!.By);
        Assert.Equal(41, s.LastSession.BootSeconds);
        Assert.Equal(2400, s.LastSession.Players!["LPmitKev"]);
        Assert.Equal(1200, s.LastSession.Players["rewinside"]);
        Assert.Equal(2400, s.Day.OnlineSeconds);
        Assert.Equal(2400, s.Week.OnlineSeconds);
        Assert.Equal(1, s.Day.Wakes);
        Assert.Equal(2, s.Day.Peak);
        Assert.Equal(24, s.Day.OnlineBuckets.Length);
        Assert.Equal(7, s.Week.PeakBuckets.Length);
        Assert.Equal(2400, s.Week.OnlineBuckets[^1]);
        Assert.Equal(["LPmitKev", "rewinside"], s.Players.Select(p => p.Name));
        Assert.Equal(1, s.Players[0].Sessions);
    }

    [Fact]
    public void MotdNumbersMatchTheSummaryAndTheCharts()
    {
        var h = Store();
        Assert.Equal(new MotdHistory(), h.ForMotd());

        Ev(h, "server_online", who: "Zombey", duration: TimeSpan.FromSeconds(41));
        Ev(h, "player_join", "Zombey");
        Step(600);
        Ev(h, "player_join", "Dner");
        Step(60);
        Ev(h, "player_leave", "Dner");
        Ev(h, "server_sleeping");
        var slept = _time.GetUtcNow();
        Step(3600);
        Ev(h, "server_online");

        var m = h.ForMotd();
        Assert.Equal((TimeSpan.FromSeconds(660), slept, null, 41), (m.LastRun, m.AsleepSince, m.WokenBy, m.BootSeconds));
        Assert.Equal((slept, h.Summary().Players[0].Name), (m.LastSeen, m.TopPlayer));
        Assert.Equal((h.Trend("week", 0)!.Wakes, h.Trend("month", 0)!.SavedSeconds), (m.WakesWeek, m.SavedSeconds));
        Assert.Equal((1, 3600), (m.WakesWeek, m.SavedSeconds));
    }

    [Fact]
    public void EntriesKnowWhoAskedAndDefaultToAuto()
    {
        var h = Store();
        Ev(h, "wake_started");
        using (EventOrigin.Enter("web"))
        {
            Ev(h, "setting_changed");
        }

        Ev(h, "server_online");

        Assert.Equal(["auto", "web", "auto"], h.Recent(10).Select(e => e.Source));
    }

    [Fact]
    public void BelowLevelIsNotKeptButSessionsStillCount()
    {
        var h = Store();
        h.MinLevel = "warning";
        var pushed = new List<string>();
        h.Logged += (_, e) => pushed.Add(e.Event);
        Ev(h, "ssh_command");
        Ev(h, "server_online");
        Ev(h, "player_join", "Paluten");
        Step(60);
        Ev(h, "hostname_blocked");
        Assert.Equal(["hostname_blocked"], h.Recent(10).Select(e => e.Event));
        Assert.Equal(["hostname_blocked"], pushed);
        Assert.Equal(60, h.Summary().LastSession!.Players!["Paluten"]);
    }

    [Fact]
    public void OldTuiEntriesReadAsCli()
    {
        File.WriteAllText(Path, """{"events":[{"time":"2026-11-20T11:00:00+00:00","event":"wake_started","source":"tui","text":"waking"}]}""");
        Assert.Equal("cli", Store().Recent(1).Single().Source);
    }

    [Fact]
    public void LogOnlyEventsGetTheirOwnText()
    {
        var h = Store();
        h.Record(new WebhookEvent { Name = "player_transferred", Player = "Gronkh", Host = "example.duckdns.org:25565" });
        h.Record(new WebhookEvent { Name = "setting_changed", Reason = "sleep.idle_minutes: 10 → 15", Who = "cli" });
        Assert.Equal(["Gronkh transferred to example.duckdns.org:25565", "Setting sleep.idle_minutes: 10 → 15 (cli)"], h.Recent(2).Select(e => e.Text));
    }

    [Fact]
    public void SurvivesRestartAndClosesCrashLeftovers()
    {
        var h = Store();
        Ev(h, "server_online");
        Ev(h, "player_join", "LPmitKev");
        Step(100);
        Ev(h, "wake_denied_list", "MrMoregame");

        // process dies here, starts again later
        Step(5000);
        var again = Store();
        var s = again.Summary();
        Assert.Equal(100, s.Players.Single().Seconds);
        Assert.Equal(100, s.Day.OnlineSeconds);
        Assert.Equal(1, s.Day.Denied);
        Assert.Equal(3, again.Recent(10).Count);
        Assert.Contains("MrMoregame", again.Recent(10)[^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void JoinWithoutOnlineStartsASession()
    {
        var h = Store();
        Ev(h, "player_join", "LPmitKev");
        Step(60);
        var s = h.Summary();
        Assert.Equal(60, s.Day.OnlineSeconds);
        Assert.Equal(60, s.Players[0].Seconds);
        Assert.Null(s.LastSession!.End);
    }

    [Fact]
    public void OldStuffIsPrunedButLastSessionStays()
    {
        var h = Store();
        Ev(h, "server_online");
        Ev(h, "server_stopped");
        _time.Advance(TimeSpan.FromDays(20));
        Ev(h, "wake_denied_schedule", "LPmitKev");
        var s = h.Summary();
        Assert.NotNull(s.LastSession);
        Assert.Equal(0, s.Week.OnlineSeconds);
        Assert.Single(h.Recent(100));
    }

    [Fact]
    public void BrokenFileIsKeptAside()
    {
        File.WriteAllText(Path, "{nope");
        var h = Store();
        Ev(h, "server_online");
        Assert.Equal("{nope", File.ReadAllText(Path + ".bad"));
        Assert.Contains("server_online", File.ReadAllText(Path), StringComparison.Ordinal);
    }

    [Fact]
    public void LoggedFires()
    {
        var h = Store();
        LogEntry? got = null;
        h.Logged += (_, e) => got = e;
        Ev(h, "player_join", "LPmitKev");
        Assert.Equal("LPmitKev joined", got!.Text);
    }

    private HistoryStore Store() => new(Path, _time, NullLogger<HistoryStore>.Instance);

    private void Step(int seconds) => _time.Advance(TimeSpan.FromSeconds(seconds));

    private void Ev(HistoryStore h, string name, string? player = null, string? who = null, TimeSpan? duration = null) =>
        h.Record(new WebhookEvent { Name = name, Time = _time.GetUtcNow(), Player = player, Who = who, Duration = duration });
}
