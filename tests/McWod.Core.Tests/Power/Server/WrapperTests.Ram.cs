namespace McWod.Core.Tests.Power.Server;

// props-get: PC memory without Minecraft
public sealed partial class WrapperTests
{
    [Fact]
    public void RunningContainerInGiBIsLeftOut() => Assert.Equal("3145728", SystemKb("false", "1GiB / 8GiB"));

    [Fact]
    public void RunningContainerInMiBIsLeftOut() => Assert.Equal("3670016", SystemKb("false", "512MiB / 8GiB"));

    [Fact]
    public void StoppedContainerLeavesAllAsSystem() => Assert.Equal("4194304", SystemKb("false", "1GiB / 8GiB", string.Empty));

    [Fact]
    public void CgroupCountsWithoutCache()
    {
        // the fake docker answers inspect with FAKE_RUNNING, so that is the container id
        var g = Path.Combine(dir, "cgroup", "system.slice", "docker-true.scope");
        Directory.CreateDirectory(g);
        File.WriteAllText(Path.Combine(g, "memory.current"), "2147483648\n");
        File.WriteAllText(Path.Combine(g, "memory.stat"), "anon 1\ninactive_file 1073741824\n");
        Assert.Equal("3145728", SystemKb("true", "9GiB / 9GiB"));
    }

    // 32 GiB total, 28 GiB available = 4 GiB in use
    private string MemInfo()
    {
        var f = Path.Combine(dir, "meminfo");
        File.WriteAllText(f, "MemTotal:       33554432 kB\nMemFree:         100 kB\nMemAvailable:   29360128 kB\n");
        extraEnv["MC_MEMINFO"] = f;
        extraEnv["MC_CGROUP_ROOT"] = Path.Combine(dir, "cgroup");
        return Env("MC_BACKEND=compose\nMC_TYPE=PAPER\n");
    }

    private string SystemKb(string running, string stats, string psOut = "abc")
    {
        var script = MemInfo();
        World("world");
        ps = psOut;
        extraEnv["FAKE_STATS"] = stats;
        var (code, o, _) = Run("props-get", running, script);
        Assert.Equal(0, code);
        Assert.Contains("sys.mem-total-kb=33554432\n", o, StringComparison.Ordinal);
        return o.Split('\n').Single(l => l.StartsWith("sys.mem-system-kb=", StringComparison.Ordinal))[18..];
    }
}
