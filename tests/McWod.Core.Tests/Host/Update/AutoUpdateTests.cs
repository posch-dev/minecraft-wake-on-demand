using McWod.Host.Update;

namespace McWod.Core.Tests.Host.Update;

public sealed class AutoUpdateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("1.3.0", 2, null, true, true)]
    [InlineData("1.3.0", 1, null, true, false)]
    [InlineData("1.3.0", 5, null, false, false)]
    [InlineData("1.3.0", 5, "1.3.0", true, false)]
    [InlineData("2.0.0", 30, null, true, false)]
    [InlineData("1.3.0", 5, "1.2.0", true, true)]
    public void StartsOnlyWhenOldCalmSameMajorAndNotSkipped(string version, int days, string? skipped, bool idle, bool go) =>
        Assert.Equal(go, AutoUpdate.Ready(Rel(version, days), "1.2.0", Now, skipped, idle));

    [Fact]
    public void ReleaseWithoutDateWaits() => Assert.False(AutoUpdate.Ready(new ReleaseInfo("1.3.0", null, "u"), "1.2.0", Now, null, true));

    [Theory]
    [InlineData("rolled_back", "did not start", true)]
    [InlineData("rollback_failed", "did not start", true)]
    [InlineData("rolled_back", "interrupted", false)]
    [InlineData("refused", "download or checksum failed", false)]
    [InlineData("refused", "image pull failed", false)]
    [InlineData("updated", "", false)]
    public void OnlyAVersionThatDidNotStartIsSkipped(string result, string reason, bool bad) =>
        Assert.Equal(bad, new UpdateResult("1.3.0", "1.2.0", result, reason).Bad);

    [Fact]
    public void ResultFileIsReadOrIgnored()
    {
        var dir = Directory.CreateTempSubdirectory("mcwod-result").FullName;
        try
        {
            Assert.Null(UpdateResult.Read(dir));
            File.WriteAllText(Path.Combine(dir, UpdateResult.FileName), """{"version":"1.3.0","from":"1.2.0","result":"rolled_back","reason":"did not start"}""");
            var (r, _) = UpdateResult.Read(dir)!.Value;
            Assert.Equal(new UpdateResult("1.3.0", "1.2.0", "rolled_back", "did not start"), r);
            Assert.True(r.Bad);
            File.WriteAllText(Path.Combine(dir, UpdateResult.FileName), """{"result":"weird"}""");
            Assert.Null(UpdateResult.Read(dir));
            File.WriteAllText(Path.Combine(dir, UpdateResult.FileName), "not json");
            Assert.Null(UpdateResult.Read(dir));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static ReleaseInfo Rel(string v, int daysOld) => new(v, Now.AddDays(-daysOld), "u");
}
