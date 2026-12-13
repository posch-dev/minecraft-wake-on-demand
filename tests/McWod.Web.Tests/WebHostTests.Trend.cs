namespace McWod.Web.Tests;

/// <summary>charts numbers: the range goes to the trend command, the reply is passed on.</summary>
public sealed partial class WebHostTests
{
    [Fact]
    public async Task TrendPassesTheRangeToTheControlCommand()
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/trend/month", UriKind.Relative));

        Assert.Equal("trend month", sent[^1]);
        Assert.Contains("\"type\":\"trend\"", text, StringComparison.Ordinal);
        Assert.Contains("\"name\":\"Gronkh\",\"seconds\":3600,\"sessions\":2", text, StringComparison.Ordinal);
    }
}
