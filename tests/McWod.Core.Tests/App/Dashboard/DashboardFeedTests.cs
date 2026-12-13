using McWod.App.Control;
using McWod.App.Dashboard;
using McWod.Notify.History;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.App.Dashboard;

public class DashboardFeedTests
{
    private readonly List<string> _calls = [];
    private string _state = "asleep";
    private bool _down;

    [Fact]
    public async Task AsleepNeverOpensSsh()
    {
        var f = new DashboardFeed(Send);
        await f.RefreshAsync(default);
        await f.RefreshHeavyAsync(true, default);
        Assert.DoesNotContain("stats", _calls);
        Assert.DoesNotContain("props", _calls);
        Assert.True(f.Snapshot.Connected);
        Assert.Single(f.Snapshot.Events);
    }

    [Fact]
    public async Task OnlineReadsStatsEveryTimePropsOnce()
    {
        _state = "online";
        var f = new DashboardFeed(Send);
        await f.RefreshAsync(default);
        await f.RefreshHeavyAsync(false, default);
        await f.RefreshHeavyAsync(false, default);
        Assert.Equal(2, _calls.Count(c => c == "stats"));
        Assert.Single(_calls, c => c == "props");
        Assert.Equal([20.0, 20.0], f.Snapshot.TpsHistory);
        Assert.Equal("w", f.Snapshot.Props!["level-name"]);
    }

    [Fact]
    public async Task PropsStayAfterSleepAndLoadClears()
    {
        _state = "online";
        var f = new DashboardFeed(Send);
        await f.RefreshAsync(default);
        await f.RefreshHeavyAsync(false, default);
        _state = "asleep";
        await f.RefreshAsync(default);
        await f.RefreshHeavyAsync(false, default);
        Assert.Null(f.Snapshot.Stats);
        Assert.NotNull(f.Snapshot.Props);
    }

    [Fact]
    public async Task DownKeepsOldDataAndSaysWhy()
    {
        var f = new DashboardFeed(Send);
        await f.RefreshAsync(default);
        _down = true;
        await f.RefreshAsync(default);
        Assert.False(f.Snapshot.Connected);
        Assert.Equal("no socket", f.Snapshot.Error);
        Assert.NotNull(f.Snapshot.History);
        _down = false;
        await f.RefreshAsync(default);
        Assert.True(f.Snapshot.Connected);
    }

    private Task<ControlResponse> Send(ControlRequest r, CancellationToken ct)
    {
        _calls.Add(r.Cmd!);
        if (_down)
        {
            throw new IOException("no socket");
        }

        return Task.FromResult<ControlResponse>(r.Cmd switch
        {
            "status" => new StatusReply { Ok = true, State = _state, Players = [] },
            "history" => new HistoryReply { Ok = true, History = new HistorySummary() },
            "events" => new EventsReply { Ok = true, Events = [new LogEntry { Event = "x", Text = "t" }] },
            "stats" => new StatsReply { Ok = true, Stats = new ServerStats { Tps = 20 } },
            _ => new PropsReply { Ok = true, Props = new Dictionary<string, string> { ["level-name"] = "w" } },
        });
    }
}
