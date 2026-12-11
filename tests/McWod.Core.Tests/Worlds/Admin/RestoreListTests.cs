using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class RestoreListTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void BothKindsNewestFirst()
    {
        var list = RestoreList.Choices([Info("world", 3), Info("world", 1)], [Info("server", 2)]);
        Assert.Equal([1, 2, 3], list.Select(c => (int)(Now - c.Backup.Created).TotalDays));
        Assert.Equal([false, true, false], list.Select(c => c.Auto));
        Assert.Equal(["world-restore", "world-restore-auto", "world-restore"], list.Select(c => c.Command));
    }

    [Fact]
    public void NetherAndEndArchivesLeftOut()
    {
        var list = RestoreList.Choices([Info("world", 1), Info("world_nether", 1), Info("world_the_end", 1)], []);
        Assert.Equal("world", Assert.Single(list).Backup.World);
    }

    [Fact]
    public void LabelShowsKindAndSize()
    {
        var label = RestoreList.Choices([Info("world", 1)], [Info("server", 2)]).Select(c => c.Label).ToList();
        Assert.Contains("world", label[0]);
        Assert.EndsWith("5M", label[0]);
        Assert.Contains("auto", label[1]);
        Assert.DoesNotContain("server", label[1]);
    }

    private static BackupInfo Info(string world, int daysAgo) => new() { File = $"{world}-{daysAgo}.tar.gz", World = world, SizeBytes = 5 << 20, Created = Now.AddDays(-daysAgo) };
}
