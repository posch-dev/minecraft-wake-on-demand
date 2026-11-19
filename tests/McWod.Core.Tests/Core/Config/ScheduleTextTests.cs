using McWod.Core.Config;

namespace McWod.Core.Tests.Config;

public class ScheduleTextTests
{
    [Fact]
    public void SetRejectsOverlapWithOtherMode()
    {
        var l = new List<ScheduleConfig>();
        ScheduleText.Set(l, "on", "18:00-19:00");
        ScheduleText.Set(l, "off", "17:00-20:00");
        Assert.Throws<ConfigException>(() => ScheduleText.CheckOverlap(l));
        ScheduleText.Set(l, "off", "19:00-07:00");
        ScheduleText.CheckOverlap(l);
    }

    [Fact]
    public void MovingBothWindowsAtOnceChecksNewAgainstNew()
    {
        var l = new List<ScheduleConfig> { new() { Mode = "on", From = "18:00", To = "19:00" }, new() { Mode = "off", From = "19:00", To = "07:00" } };
        ScheduleText.Set(l, "off", "18:00-07:00");
        ScheduleText.Set(l, "on", "08:00-09:00");
        ScheduleText.CheckOverlap(l);
    }

    [Fact]
    public void EmptyWhenNoWindow() => Assert.Equal(string.Empty, ScheduleText.Format([], "off"));

    [Fact]
    public void ShowsDaysOnlyWhenNotEveryDay()
    {
        var every = new ScheduleConfig { Mode = "off", From = "23:00", To = "07:00" };
        var fri = new ScheduleConfig { Mode = "on", Days = ["mon", "fri"], From = "18:00", To = "23:00" };
        Assert.Equal("23:00-07:00", ScheduleText.Format([every], "off"));
        Assert.Equal("mon,fri 18:00-23:00", ScheduleText.Format([every, fri], "on"));
    }

    [Fact]
    public void SetAddsThenReplacesInPlace()
    {
        var list = new List<ScheduleConfig> { new() { Mode = "on", From = "18:00", To = "23:00" } };
        ScheduleText.Set(list, "off", "Mon,Tue 23:00-06:00");
        Assert.Equal(["on", "off"], list.Select(s => s.Mode));
        Assert.Equal(["mon", "tue"], list[1].Days);

        ScheduleText.Set(list, "on", "sat 10:00-12:00");
        Assert.Equal(["on", "off"], list.Select(s => s.Mode));
        Assert.Equal("sat 10:00-12:00", ScheduleText.Format(list, "on"));
    }

    [Fact]
    public void EmptyTextRemovesTheWindow()
    {
        var list = new List<ScheduleConfig> { new() { Mode = "off", From = "23:00", To = "07:00" } };
        ScheduleText.Set(list, "off", "   ");
        Assert.Empty(list);
        ScheduleText.Set(list, "off", string.Empty);
        Assert.Empty(list);
    }

    [Theory]
    [InlineData("23:00")]
    [InlineData("23:00-06:00-07:00")]
    [InlineData("mon 23:00-06:00 extra")]
    public void BadShapeIsRefused(string text)
    {
        var list = new List<ScheduleConfig>();
        Assert.Throws<ConfigException>(() => ScheduleText.Set(list, "off", text));
        Assert.Empty(list);
    }
}
