using McWod.Core.Events;
using McWod.Notify.History;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Notify.History;

public sealed class HistoryTrendTests
{
    // a Monday, noon, in a zone 2 h ahead of UTC
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero));

    public HistoryTrendTests() => _time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("t", TimeSpan.FromHours(2), "t", "t"));

    [Fact]
    public void UnknownRangeIsNull() => Assert.Null(Store().Trend("year", 0));

    [Fact]
    public void WeekCountsOnlineWakesAndSavedHours()
    {
        var h = Store();
        Ev(h, "server_online", duration: TimeSpan.FromSeconds(40));
        Ev(h, "player_join", "Gronkh");
        Step(3600);
        Ev(h, "player_leave", "Gronkh");
        Ev(h, "server_sleeping");
        Step(3600 * 3);

        var t = h.Trend("week", 100)!;

        Assert.Equal(3600, t.OnlineSeconds);
        Assert.Equal(1, t.Wakes);
        Assert.Equal(3600 * 3, t.SavedSeconds);
        Assert.Equal(0.3, t.SavedKwh);
        Assert.Equal("Gronkh", Assert.Single(t.Players).Name);
        Assert.Equal(3600, t.Players[0].Seconds);
        Assert.Equal(7, t.OnlineBuckets.Length);
    }

    [Fact]
    public void NoWattsNoKwh()
    {
        var h = Store();
        Ev(h, "server_online");
        Ev(h, "server_sleeping");
        Assert.Null(h.Trend("day", 0)!.SavedKwh);
    }

    [Fact]
    public void HeatSplitsAtLocalHoursAndStartsOnMonday()
    {
        var h = Store();
        Ev(h, "server_online");
        Step(1800);
        Ev(h, "player_join", "Notch");
        Step(3600);
        Ev(h, "player_leave", "Notch");

        var heat = h.Trend("month", 0)!.Heat;

        // 12:30 UTC = 14:30 local Monday, 30 min in hour 14, 30 min in hour 15
        Assert.Equal(1800, heat[14]);
        Assert.Equal(1800, heat[15]);
        Assert.Equal(3600, heat.Sum());
    }

    private HistoryStore Store() => new(null, _time, NullLogger<HistoryStore>.Instance);

    private void Step(int seconds) => _time.Advance(TimeSpan.FromSeconds(seconds));

    private void Ev(HistoryStore h, string name, string? player = null, TimeSpan? duration = null) =>
        h.Record(new WebhookEvent { Name = name, Time = _time.GetUtcNow(), Player = player, Duration = duration });
}
