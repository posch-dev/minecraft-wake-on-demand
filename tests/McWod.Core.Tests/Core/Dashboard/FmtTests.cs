using McWod.Core.Dashboard;

namespace McWod.Core.Tests.Dashboard;

public class FmtTests
{
    [Theory]
    [InlineData(41, "41s")]
    [InlineData(300, "5m")]
    [InlineData(13260, "3h 41m")]
    [InlineData(200000, "2d 7h")]
    [InlineData(-5, "0s")]
    public void Duration(int seconds, string expected) => Assert.Equal(expected, Fmt.Duration(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Bytes()
    {
        Assert.Equal("2.3G", Fmt.Bytes((long)(2.3 * (1L << 30))));
        Assert.Equal("512M", Fmt.Bytes(512L << 20));
        Assert.Equal("40K", Fmt.Bytes(40 * 1024));
    }

    [Fact]
    public void WhenToday()
    {
        var now = new DateTimeOffset(2026, 11, 20, 18, 0, 0, TimeSpan.Zero).ToLocalTime();
        Assert.Equal(now.AddHours(-2).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), Fmt.When(now.AddHours(-2), now));
        Assert.Matches("^[A-Z][a-z]{2} \\d\\d:\\d\\d$", Fmt.When(now.AddDays(-2), now));
        Assert.Matches("^[A-Z][a-z]{2} \\d+$", Fmt.When(now.AddDays(-20), now));
    }
}
