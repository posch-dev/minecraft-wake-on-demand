using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public sealed class RamLimitTests
{
    [Theory]
    [InlineData(4, 1, 2)]
    [InlineData(8, 1.5, 5)]
    [InlineData(32, 3, 26)]
    [InlineData(2, 2, 1)]
    public void MaxIsNinetyPercentOfTheRestFloored(double total, double system, int max) =>
        Assert.Equal(max, ServerProps.MaxGigabytes(total, system));

    [Fact]
    public void LimitHasANoteWithTheNumbers()
    {
        var (max, note) = ServerProps.RamLimit(Pc(32, 3), 4);
        Assert.Equal(26, max);
        Assert.Contains("32 GB total, 3 GB", note, StringComparison.Ordinal);
    }

    [Fact]
    public void SavedValueAboveTheLimitStays() => Assert.Equal(30, ServerProps.RamLimit(Pc(32, 3), 30).Max);

    [Fact]
    public void UnknownPcKeepsTheOldLimit() => Assert.Equal((99, null), ServerProps.RamLimit(new Dictionary<string, string>(), 4));

    private static Dictionary<string, string> Pc(long totalGb, long systemGb) => new()
    {
        ["sys.mem-total-kb"] = (totalGb * 1024 * 1024).ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["sys.mem-system-kb"] = (systemGb * 1024 * 1024).ToString(System.Globalization.CultureInfo.InvariantCulture),
    };
}
