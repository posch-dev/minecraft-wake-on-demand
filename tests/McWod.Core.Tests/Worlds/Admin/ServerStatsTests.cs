using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class ServerStatsTests
{
    [Fact]
    public void StatsFromDocker()
    {
        var s = ServerStats.Parse("cpu 34.5% mem 5.1GiB / 8GiB\ndisk 2048 10\n");
        Assert.Equal(34.5, s.CpuPercent);
        Assert.Equal((long)(5.1 * (1L << 30)), s.MemUsedBytes);
        Assert.Equal(8L << 30, s.MemLimitBytes);
        Assert.Equal(2048 * 1024, s.DiskUsedBytes);
        Assert.Equal(10 * 1024, s.DiskFreeBytes);
    }

    [Fact]
    public void StatsReadsTotalsAndBackupDisk()
    {
        var s = ServerStats.Parse("disk 2048 10 100\nbackup-disk 5 50\n");
        Assert.Equal(100 * 1024, s.DiskTotalBytes);
        Assert.Equal(5 * 1024, s.BackupFreeBytes);
        Assert.Equal(50 * 1024, s.BackupTotalBytes);

        // old wrapper: no totals, no backup disk
        var old = ServerStats.Parse("disk 2048 10\n");
        Assert.Null(old.DiskTotalBytes);
        Assert.Null(old.BackupFreeBytes);
    }

    [Fact]
    public void StatsSystemdAndAsleep()
    {
        var s = ServerStats.Parse("mem 1000B\ndisk 1 2");
        Assert.Null(s.CpuPercent);
        Assert.Equal(1000, s.MemUsedBytes);
        Assert.Null(s.MemLimitBytes);

        // memory "[not set]" or nothing at all
        Assert.Null(ServerStats.Parse("mem [not set]B\ndisk 1 2").MemUsedBytes);
        Assert.Null(ServerStats.Parse("disk 1 2").CpuPercent);
    }

    [Theory]
    [InlineData("§6TPS from last 1m, 5m, 15m: §a*20.0, §a19.8, §a19.9", 20.0)]
    [InlineData("§6Server tick times §e(§7avg§e/§7min§e/§7max§e)§6 from last 5s§7,§6 10s§7,§6 1m§e:\n§6◴ §a2.1§7/§a1.2§7/§a5.3§7, §a2.0", 2.1)]
    [InlineData("Unknown or incomplete command, see below for error\ntps<--[HERE]", null)]
    [InlineData("Unknown command. Type \"/help\" for help.", null)]
    public void TickReplies(string reply, double? expected) =>
        Assert.Equal(expected, ServerStats.ParseTick(reply));
}
