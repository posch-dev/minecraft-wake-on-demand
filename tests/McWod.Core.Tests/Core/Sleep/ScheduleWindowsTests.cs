using McWod.Core.Config;
using McWod.Core.Sleep;

namespace McWod.Core.Tests.Sleep;

public sealed class ScheduleWindowsTests
{
    [Fact]
    public void InsideAndBoundaries()
    {
        var s = new[] { Off("08:00", "10:00") };
        Assert.Equal(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(19, 8, 0)));
        Assert.Equal(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(19, 9, 59)));
        Assert.Equal(TimeSpan.FromHours(22), ScheduleWindows.Until(s, "off", At(19, 10, 0)));
        Assert.Equal(TimeSpan.FromMinutes(1), ScheduleWindows.Until(s, "off", At(19, 7, 59)));
    }

    [Fact]
    public void ActiveEndCrossesMidnight()
    {
        var s = new[] { Off("23:00", "06:00", "fri") };
        Assert.Equal(At(21, 6, 0), ScheduleWindows.ActiveEnd(s, "off", At(21, 2, 0))); // fri night, now sat
        Assert.Null(ScheduleWindows.ActiveEnd(s, "off", At(20, 2, 0)));
        Assert.Null(ScheduleWindows.ActiveEnd(s, "off", At(21, 6, 0)));
    }

    [Fact]
    public void ForcedOnBeatsForcedOff()
    {
        var on = new ScheduleConfig { Mode = "on", From = "18:00", To = "19:00" };
        var s = new[] { Off("17:00", "20:00"), on };
        Assert.Null(ScheduleWindows.ActiveEnd(s, "off", At(19, 18, 30)));
        Assert.Equal(At(19, 18, 0), ScheduleWindows.ActiveEnd(s, "off", At(19, 17, 30)));
        Assert.Equal(TimeSpan.FromMinutes(30), ScheduleWindows.Until(s, "off", At(19, 18, 30)));
        Assert.Equal(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(19, 19, 30)));
        Assert.True(ScheduleWindows.Overlap(s[0], on));
        Assert.False(ScheduleWindows.Overlap(Off("19:00", "07:00"), on));
    }

    [Fact]
    public void WrongModeIgnored() =>
        Assert.Null(ScheduleWindows.Until([Off("08:00", "10:00")], "on", At(19, 9, 0)));

    [Fact]
    public void CrossesMidnight()
    {
        var s = new[] { Off("23:00", "06:00") };
        Assert.Equal(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(19, 23, 0)));
        Assert.Equal(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(19, 23, 59)));
        Assert.Equal(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(20, 0, 0)));
        Assert.Equal(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(20, 5, 59)));
        Assert.Equal(TimeSpan.FromHours(17), ScheduleWindows.Until(s, "off", At(20, 6, 0)));
    }

    [Fact]
    public void DaysMeanStartDay()
    {
        // fri 23:00 - sat 06:00 only
        var s = new[] { Off("23:00", "06:00", "fri") };
        Assert.NotEqual(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(19, 23, 30)));
        Assert.Equal(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(20, 23, 30)));
        Assert.Equal(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(21, 3, 0)));
        Assert.NotEqual(TimeSpan.Zero, ScheduleWindows.Until(s, "off", At(22, 3, 0)));
    }

    [Fact]
    public void NextWindowAcrossDays()
    {
        var s = new[] { Off("08:00", "10:00", "mon") };
        Assert.Equal(TimeSpan.FromHours(95), ScheduleWindows.Until(s, "off", At(19, 9, 0)));
    }

    // 2026-11-19 is a thursday
    private static DateTime At(int day, int h, int m) => new(2026, 11, day, h, m, 0, DateTimeKind.Local);

    private static ScheduleConfig Off(string from, string to, params string[] days) =>
        new() { Mode = "off", From = from, To = to, Days = [.. days] };
}
