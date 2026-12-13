using McWod.App.Dashboard;
using McWod.Core.Events;
using McWod.Notify.History;

namespace McWod.Core.Tests.App.Dashboard;

public class LogModelTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 20, 18, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("wake_started", "wake")]
    [InlineData("wake_failed", "wake")]
    [InlineData("wake_denied_list", "deny")]
    [InlineData("hostname_blocked", "deny")]
    [InlineData("ip_rate_limited", "deny")]
    [InlineData("player_first_join", "player")]
    [InlineData("wake_suspended", "state")]
    [InlineData("wake_resumed", "state")]
    [InlineData("server_online", "state")]
    [InlineData("dyndns_failed", "state")]
    public void GroupsEvents(string name, string group) => Assert.Equal(group, LogModel.Group(name));

    [Fact]
    public void FilterAndSearchPickRows()
    {
        var m = new LogModel();
        m.Load([E(1, "wake_started", null, "waking up, requested by Gronkh"), E(2, "player_join", "Notch", "Notch joined (2/10)"), E(3, "wake_denied_list", "Technoblade", "Technoblade not on the wake list")]);
        Assert.Equal(3, m.Selected("all", string.Empty, "info").Count());
        Assert.Single(m.Selected("wake", string.Empty, "info"));
        Assert.Single(m.Selected("deny", string.Empty, "info"));
        Assert.Single(m.Selected("all", "gronkh", "info"));
        Assert.Single(m.Selected("all", "NOTCH", "info"));
        Assert.Empty(m.Selected("player", "gronkh", "info"));
    }

    [Fact]
    public void SourceAndTimeRangeNarrowTheRows()
    {
        var m = new LogModel();
        var web = E(10, "setting_changed");
        web.Source = "web";
        m.Load([E(1, "wake_started"), web, E(20, "server_online")]);

        Assert.Equal(["web"], m.Selected("all", string.Empty, "info", "web").Select(e => e.Source));
        Assert.Equal(2, m.Selected("all", string.Empty, "info", "auto").Count());
        Assert.Equal(2, m.Selected("all", string.Empty, "info", "all", T0.AddSeconds(10), T0.AddSeconds(20)).Count());
        Assert.Single(m.Selected("all", string.Empty, "info", "all", null, T0.AddSeconds(5)));
    }

    [Fact]
    public void LevelHidesLower()
    {
        var m = new LogModel();
        m.Load([E(1, "ssh_command"), E(2, "player_join", "Notch"), E(3, "hostname_blocked"), E(4, "wake_failed")]);
        Assert.Equal(4, m.Selected("all", string.Empty, "debug").Count());
        Assert.Equal(3, m.Selected("all", string.Empty, "info").Count());
        Assert.Equal(["hostname_blocked", "wake_failed"], m.Selected("all", string.Empty, "warning").Select(e => e.Event));
    }

    [Theory]
    [InlineData("ssh_command", "debug")]
    [InlineData("server_online", "info")]
    [InlineData("setting_changed", "info")]
    [InlineData("web_login_failed", "warning")]
    [InlineData("backup_failed", "error")]
    public void EventLevels(string name, string level) => Assert.Equal(level, LogEvents.Level(name));

    private static LogEntry E(int sec, string ev, string? player = null, string text = "x") =>
        new() { Time = T0.AddSeconds(sec), Event = ev, Player = player, Text = text };
}
