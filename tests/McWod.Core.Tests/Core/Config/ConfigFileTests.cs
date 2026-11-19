using McWod.Core.Config;

namespace McWod.Core.Tests.Config;

public sealed class ConfigFileTests : IDisposable
{
    private const string Minimal = """
        servers:
          - mac: "AA:BB:CC:DD:EE:FF"
            ip: "192.168.1.50"
            ssh:
              user: me
        """;

    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-cf").FullName;

    private string Cfg => Path.Combine(_dir, "config.yml");

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void UpdateWritesTheChangeAndKeepsTheRest()
    {
        File.WriteAllText(Cfg, Minimal);
        ConfigFile.Update(Cfg, c => c.Watcher.ListenPort = 25570);

        var back = ConfigLoader.Load(Cfg, _ => null);
        Assert.Equal(25570, back.Watcher.ListenPort);
        Assert.Equal("AA:BB:CC:DD:EE:FF", back.Servers[0].Mac);
        Assert.Equal(10, back.Servers[0].Sleep.IdleMinutes);
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void WakeBlacklistSavesAndRejectsBadNames()
    {
        File.WriteAllText(Cfg, Minimal);
        ConfigFile.Update(Cfg, c => c.Servers[0].WakeBlacklist = ["Zombey", "Dner"]);
        Assert.Equal(["Zombey", "Dner"], ConfigLoader.Load(Cfg, _ => null).Servers[0].WakeBlacklist);
        Assert.Throws<ConfigException>(() => ConfigFile.Update(Cfg, c => c.Servers[0].WakeBlacklist = ["bad name"]));
    }

    [Fact]
    public void DuckDnsDomainChangeLeavesNoOldName()
    {
        File.WriteAllText(Cfg, Minimal + "\nduckdns:\n  enabled: true\n  domain: old\n  token: t\n");
        ConfigFile.Update(Cfg, c => c.DuckDns.Domain = "new");
        Assert.DoesNotContain("old.duckdns.org", File.ReadAllText(Cfg), StringComparison.Ordinal);
        Assert.Equal("new", ConfigLoader.Load(Cfg, _ => null).DuckDns.Domain);
    }

    [Fact]
    public void FileIsOwnerOnly()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        File.WriteAllText(Cfg, Minimal);
        File.SetUnixFileMode(Cfg, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        ConfigFile.Update(Cfg, c => c.Web.Port = 8080);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Cfg));
    }

    [Fact]
    public void RejectedChangeLeavesTheFileAlone()
    {
        File.WriteAllText(Cfg, Minimal);
        var e = Assert.Throws<ConfigException>(() => ConfigFile.Update(Cfg, c => c.Watcher.ListenPort = 0));
        Assert.Contains("listen_port", e.Message);
        Assert.Equal(Minimal, File.ReadAllText(Cfg));
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void ParallelUpdatesAllLand()
    {
        File.WriteAllText(Cfg, Minimal);
        Parallel.For(0, 20, i => ConfigFile.Update(Cfg, c => c.Servers[0].WakeList.Add($"Gronkh{i}")));

        Assert.Equal(20, ConfigLoader.Load(Cfg, _ => null).Servers[0].WakeList.Count);
        Assert.NotEqual(ConfigFile.HandEdit, ConfigFile.SourceOf(Cfg));
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void ValuesOnlyInTheEnvironmentCanBeEditedAndStayOutOfTheFile()
    {
        var vars = new Dictionary<string, string> { ["MCWOD_SERVER_MAC"] = "AA:BB:CC:DD:EE:FF", ["MCWOD_SERVER_IP"] = "192.168.1.50", ["MCWOD_SERVER_SSH_USER"] = "me" };
        string? Env(string k) => vars.GetValueOrDefault(k);
        File.WriteAllText(Cfg, "watcher:\n  listen_port: 25565\n");

        ConfigFile.Update(Cfg, c => c.Servers[0].Sleep.IdleMinutes = 25, Env);

        Assert.Equal((25, string.Empty), (ConfigLoader.LoadFile(Cfg, Env).Servers[0].Sleep.IdleMinutes, ConfigLoader.LoadFile(Cfg, Env).Servers[0].Ip));
        Assert.Equal("192.168.1.50", ConfigLoader.Load(Cfg, Env).Servers[0].Ip);
        Assert.DoesNotContain("192.168.1.50", File.ReadAllText(Cfg), StringComparison.Ordinal);
        Assert.Throws<ConfigException>(() => ConfigLoader.LoadFile(Cfg, _ => null));
    }

    [Fact]
    public void YamlRoundTripIsStable()
    {
        var yaml = Minimal + """

            web:
              enabled: true
            webhooks:
              - url: "https://example.org/hook"
                format: ntfy
                events: [server_online]
            """;
        var once = ConfigFile.ToYaml(ConfigLoader.Parse(yaml, _ => null));
        var twice = ConfigFile.ToYaml(ConfigLoader.Parse(once, _ => null));
        Assert.Equal(once, twice);
        Assert.Equal("https://example.org/hook", ConfigLoader.Parse(once, _ => null).Webhooks[0].Url);
    }
}
