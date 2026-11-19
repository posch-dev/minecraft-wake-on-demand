using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Core.Tests;

namespace McWod.Core.Tests.Config;

public sealed class ConfigReloaderTests : IDisposable
{
    private const string Base = """
        servers:
          - mac: "AA:BB:CC:DD:EE:FF"
            ip: "192.168.1.50"
            ssh:
              user: me
        """;

    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-cfg").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void LiveFieldsApplyRestartOnesAreReported()
    {
        var (r, live, log, path) = Make();
        File.WriteAllText(path, Base.Replace("ip: \"192.168.1.50\"", "ip: \"192.168.1.51\"\n    wake_list: [Gtime]\n    wake_blacklist: [Zombey]\n    sleep:\n      idle_minutes: 3", StringComparison.Ordinal));
        Assert.True(r.Reload());
        Assert.Equal(["Gtime"], live.Servers[0].WakeList);
        Assert.Equal(["Zombey"], live.Servers[0].WakeBlacklist);
        Assert.Equal(3, live.Servers[0].Sleep.IdleMinutes);
        Assert.Equal("192.168.1.50", live.Servers[0].Ip); // ip is restart only
        Assert.Contains(log.Entries, e => e.Message.Contains("servers[0].ip", StringComparison.Ordinal));
    }

    [Fact]
    public void LogLevelIsLive()
    {
        var (r, live, _, path) = Make();
        File.WriteAllText(path, Base + "\nlog:\n  level: debug\n");
        Assert.True(r.Reload());
        Assert.Equal("debug", live.Log.Level);
        Assert.Empty(ConfigReloader.RestartFields(new McWodConfig { Servers = [new ServerConfig()] }, new McWodConfig { Servers = [new ServerConfig()], Log = new LogConfig { Level = "debug" } }));
    }

    [Fact]
    public void UnknownLogLevelIsRejected()
    {
        var (r, live, _, path) = Make();
        File.WriteAllText(path, Base + "\nlog:\n  level: verbose\n");
        Assert.False(r.Reload());
        Assert.Equal("info", live.Log.Level);
    }

    [Fact]
    public void WebNeedsRestart()
    {
        var a = new McWodConfig { Servers = [new ServerConfig()] };
        var b = new McWodConfig { Servers = [new ServerConfig()], Web = new WebConfig { Port = 8080 } };
        Assert.Equal(["web"], ConfigReloader.RestartFields(a, b));
    }

    [Fact]
    public void DiskLimitsReloadInTheSameObject()
    {
        var (r, live, _, path) = Make();
        var held = live.Servers[0].Disk;
        File.WriteAllText(path, Base.Replace("ip: \"192.168.1.50\"", "ip: \"192.168.1.50\"\n    disk: {min_percent: 20, min_gb: 9}", StringComparison.Ordinal));
        Assert.True(r.Reload());
        Assert.Equal((20, 9), (held.MinPercent, held.MinGb));
    }

    [Fact]
    public void WebhooksReloadLiveAndAreNotLeaked()
    {
        var (r, live, log, path) = Make();
        var seen = new List<int>();
        r.Applied += c => seen.Add(c.Webhooks.Count);
        File.WriteAllText(path, Base + "\nwebhooks:\n  - url: https://hooks.example.test/SECRET\n");
        Assert.True(r.Reload());
        Assert.Single(live.Webhooks);
        Assert.Equal([1], seen);
        Assert.DoesNotContain(log.Entries, e => e.Message.Contains("SECRET", StringComparison.Ordinal) || e.Message.Contains("restart", StringComparison.Ordinal));
    }

    [Fact]
    public void SavedSettingIsLoggedWithItsSource()
    {
        var (r, _, _, path) = Make();
        var got = new List<string>();
        r.Notable += (_, e) => got.Add($"{e.Name}|{e.Reason}|{e.Who}");
        ConfigFile.Update(path, c => c.Servers[0].Sleep.IdleMinutes = 15);
        Assert.True(r.Reload());
        Assert.Equal(["setting_changed|servers[0].sleep.idle_minutes: 10 → 15|cli", "config_reloaded||"], got);
    }

    [Fact]
    public void HandEditCountsAsConfigFile()
    {
        var (r, _, _, path) = Make();
        ConfigFile.Update(path, c => c.Servers[0].Sleep.IdleMinutes = 15);
        r.Reload();
        var got = new List<WebhookEvent>();
        r.Notable += (_, e) => got.Add(e);
        File.WriteAllText(path, File.ReadAllText(path).Replace("idle_minutes: 15", "idle_minutes: 20", StringComparison.Ordinal));
        Assert.True(r.Reload());
        Assert.Equal(ConfigFile.HandEdit, got[0].Who);
        Assert.Equal("servers[0].sleep.idle_minutes: 15 → 20", got[0].Reason);
    }

    [Fact]
    public void BadFileKeepsOldConfig()
    {
        var (r, live, log, path) = Make();
        var got = new List<string>();
        r.Notable += (_, e) => got.Add(e.Name);
        File.WriteAllText(path, "servers: []");
        Assert.False(r.Reload());
        Assert.Equal(["config_rejected"], got);
        Assert.Single(live.Servers);
        Assert.Contains(log.Entries, e => e.Message.Contains("rejected", StringComparison.Ordinal));
    }

    private (ConfigReloader R, McWodConfig Live, ListLogger<ConfigReloader> Log, string Path) Make()
    {
        var path = Path.Combine(_dir, "config.yml");
        File.WriteAllText(path, Base);
        var live = ConfigLoader.Load(path, k => null);
        var log = new ListLogger<ConfigReloader>();
        return (new ConfigReloader(path, live, log), live, log, path);
    }
}
