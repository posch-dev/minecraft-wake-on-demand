using McWod.App.Monitors;
using McWod.Core.Config;
using McWod.Core.Tests;
using McWod.Core.Tests.Power.Server;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Minecraft.Server;
using McWod.Power.Server;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.App.Monitors;

public sealed class DiskMonitorTests
{
    private const long Gb = 1L << 30;
    private static readonly DateTimeOffset Start = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Start);
    private readonly FakeBackend _backend = new();
    private readonly FakeSshRunner _ssh = new();
    private readonly ServerInstance _server;
    private readonly ServerAdmin _admin;
    private readonly DiskMonitor _monitor;
    private readonly List<string> _seen = [];

    public DiskMonitorTests()
    {
        _server = new ServerInstance(new ServerConfig(), _backend, new FakeNet { Status = new ServerVersion("1.21.4", 769) }, _time, new ListLogger<ServerInstance>());
        _admin = new ServerAdmin(_ssh, _backend, time: _time);
        _admin.Notable += (_, e) => _seen.Add($"{e.Name}:{e.Reason}");
        _monitor = new DiskMonitor(_admin, _server, new DiskConfig(), _time, new ListLogger<DiskMonitor>());
    }

    [Theory]
    [InlineData(100, 4, true)]
    [InlineData(100, 9, false)]
    [InlineData(100, 11, false)]
    [InlineData(20, 1, true)]
    [InlineData(20, 4, false)]
    [InlineData(20, 6, false)]
    public void LowOnlyWhenBothLimitsAreHit(long totalGb, long freeGb, bool low) =>
        Assert.Equal(low, DiskLimits.Low(new ServerStats { DiskFreeBytes = freeGb * Gb, DiskTotalBytes = totalGb * Gb }, new DiskConfig()) is not null);

    [Theory]
    [InlineData(0, 5, 100, 4, true)]
    [InlineData(0, 5, 100, 6, false)]
    [InlineData(10, 0, 100, 9, true)]
    [InlineData(10, 0, 100, 11, false)]
    [InlineData(0, 0, 100, 0, false)]
    public void ZeroLimitIsOff(int pct, int gb, long totalGb, long freeGb, bool low) =>
        Assert.Equal(low, DiskLimits.Low(new ServerStats { DiskFreeBytes = freeGb * Gb, DiskTotalBytes = totalGb * Gb }, new DiskConfig { MinPercent = pct, MinGb = gb }) is not null);

    [Fact]
    public async Task ReportsOnceWhileLowAndClearsWhenFine()
    {
        await _server.RefreshAsync();
        _ssh.Output = Stats(100, 4);
        await _monitor.PollAsync(default);
        await _monitor.PollAsync(default);
        Assert.Equal(["disk_low:data 4G free of 100G"], _seen);
        Assert.NotNull(_admin.DiskProblem);

        _ssh.Output = Stats(100, 50);
        await _monitor.PollAsync(default);
        Assert.Null(_admin.DiskProblem);
    }

    [Fact]
    public async Task AsleepServerIsNotLookedAt()
    {
        _ssh.Output = Stats(100, 1);
        await _monitor.PollAsync(default);
        Assert.Empty(_ssh.Sent);
        Assert.Empty(_seen);
    }

    private static string Stats(long totalGb, long freeGb) => $"disk 1 {freeGb << 20} {totalGb << 20}\n";
}
