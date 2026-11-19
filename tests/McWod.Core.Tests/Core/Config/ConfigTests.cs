using McWod.Core.Config;
using McWod.Core.Tests;
using Microsoft.Extensions.Logging;

namespace McWod.Core.Tests.Config;

public class ConfigTests
{
    private const string Minimal = """
        servers:
          - mac: "AA:BB:CC:DD:EE:FF"
            ip: "192.168.1.50"
            ssh:
              user: me
        """;

    [Fact]
    public void LookDefaultsAndBadCorner()
    {
        var look = ConfigLoader.Parse(Minimal, Env()).Servers[0].Look;
        Assert.Equal("symbols", look.Badge);
        Assert.False(look.BadgeOnlineDot);
        Assert.Equal("bottom-right", look.BadgeCorner);
        Assert.Contains("look.badge_corner", Fail(Minimal.Replace("ip:", "look: {badge_corner: middle}\n    ip:", StringComparison.Ordinal)));
    }

    [Fact]
    public void MotdModeDefaultsToPerStateAndRejectsUnknown()
    {
        Assert.Equal("per-state", ConfigLoader.Parse(Minimal, Env()).Servers[0].Look.MotdMode);
        Assert.Equal("same", ConfigLoader.Parse(Minimal.Replace("ip:", "look: {motd_mode: same}\n    ip:", StringComparison.Ordinal), Env()).Servers[0].Look.MotdMode);
        Assert.Contains("look.motd_mode", Fail(Minimal.Replace("ip:", "look: {motd_mode: other}\n    ip:", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("true", "symbols")]
    [InlineData("false", "none")]
    [InlineData("dots", "dots")]
    [InlineData("NONE", "none")]
    public void BadgeStyleReadsOldBools(string given, string expected)
    {
        Assert.Equal(expected, ConfigLoader.Parse(Minimal.Replace("ip:", $"look: {{badge: {given}}}\n    ip:", StringComparison.Ordinal), Env()).Servers[0].Look.Badge);
        Assert.Contains("look.badge", Fail(Minimal.Replace("ip:", "look: {badge: ring}\n    ip:", StringComparison.Ordinal)));
    }

    [Fact]
    public void NoHostKeyCheckWarns()
    {
        var log = new ListLogger<ConfigTests>();
        ConfigLoader.Parse(Minimal.Replace("user: me", "user: me\n      strict_host_key: no", StringComparison.Ordinal), Env(), log);
        var (level, msg) = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warning, level);
        Assert.Contains("strict_host_key", msg, StringComparison.Ordinal);

        var quiet = new ListLogger<ConfigTests>();
        ConfigLoader.Parse(Minimal, Env(), quiet);
        Assert.Empty(quiet.Entries);
    }

    [Fact]
    public void OldWebEnabledKeyLoadsAndIsNotWrittenBack()
    {
        foreach (var v in new[] { "true", "false" })
        {
            var c = ConfigLoader.Parse(With("web:\n  enabled: " + v + "\n  port: 8080"), Env());
            Assert.Equal(8080, c.Web.Port);
            Assert.Contains("web:\n  port: 8080", ConfigFile.ToYaml(c));
        }
    }

    [Theory]
    [InlineData("false", "false", true)]
    [InlineData("false", "true", false)]
    [InlineData("true", "false", false)]
    public void OldWebOffWithoutPasswordStaysOnThisDevice(string enabled, string password, bool localOnly) =>
        Assert.Equal(localOnly, ConfigLoader.Parse(With($"web:\n  enabled: {enabled}\n  reachable_from: lan\n  require_password: {password}"), Env()).Web.LocalOnly());

    [Fact]
    public void WebPortDefaultFileAndEnv()
    {
        Assert.Equal(28565, ConfigLoader.Parse(Minimal, Env()).Web.Port);
        Assert.Equal(8080, ConfigLoader.Parse(With("web:\n  port: 8080"), Env()).Web.Port);
        Assert.Equal(8081, ConfigLoader.Parse(Minimal, Env(("MCWOD_WEB_PORT", "8081"))).Web.Port);
    }

    [Fact]
    public void WebAccessDefaultFileEnvAndBadValue()
    {
        var d = ConfigLoader.Parse(Minimal, Env()).Web;
        Assert.Equal(("lan", true), (d.ReachableFrom, d.RequirePassword));
        var f = ConfigLoader.Parse(With("web:\n  reachable_from: Localhost\n  require_password: false"), Env()).Web;
        Assert.Equal(("localhost", false), (f.ReachableFrom, f.RequirePassword));
        Assert.True(f.LocalOnly());
        var e = ConfigLoader.Parse(Minimal, Env(("MCWOD_WEB_REACHABLE_FROM", "localhost"), ("MCWOD_WEB_REQUIRE_PASSWORD", "false"))).Web;
        Assert.Equal(("localhost", false), (e.ReachableFrom, e.RequirePassword));
        Assert.Contains("web.reachable_from", Fail(With("web:\n  reachable_from: world")));
    }

    [Fact]
    public void Defaults()
    {
        var c = ConfigLoader.Parse(Minimal, Env());
        var s = c.Servers.Single();
        Assert.Equal(25565, c.Watcher.ListenPort);
        Assert.Equal("0.0.0.0", c.Watcher.ListenAddress);
        Assert.True(c.Watcher.RateLimit.Enabled);
        Assert.Equal("minecraft", s.ContainerName);
        Assert.Equal("accept-new", s.Ssh.StrictHostKey);
        Assert.Equal("broadcast", s.Wol.Mode);
        Assert.Equal("255.255.255.255", s.Wol.BroadcastAddress);
        Assert.Equal(90, s.Timeouts.Boot);
        Assert.Equal(900, s.Timeouts.BootMaxBackoff);
        Assert.True(s.Sleep.Enabled);
        Assert.Equal("stop", s.Sleep.Mode);
        Assert.Equal(10, s.Motd.MaxPlayers);
        Assert.False(c.DuckDns.Enabled);
        Assert.Null(c.Transfer.OldEnabled);
        Assert.Empty(s.WakeList);
        Assert.Empty(s.WakeBlacklist);
    }

    [Fact]
    public void SshPortDefaultsTo22AndTakesTheYamlValue()
    {
        Assert.Equal(22, ConfigLoader.Parse(Minimal, Env()).Servers[0].Ssh.Port);
        Assert.Equal(2222, ConfigLoader.Parse(Minimal.Replace("user:", "port: 2222\n      user:", StringComparison.Ordinal), Env()).Servers[0].Ssh.Port);
        Assert.Contains("ssh.port", Fail(Minimal.Replace("user:", "port: 70000\n      user:", StringComparison.Ordinal)));
    }

    [Fact]
    public void YamlValuesWin()
    {
        var c = ConfigLoader.Parse(Minimal.Replace("ip:", "mc_port: 25570\n    ip:", StringComparison.Ordinal) + "\nwatcher:\n  listen_port: 25000\n", Env());
        Assert.Equal(25000, c.Watcher.ListenPort);
        Assert.Equal(25570, c.Servers[0].McPort);
    }

    [Fact]
    public void ServersMissing() => Assert.Contains("servers", Fail("watcher:\n  listen_port: 1\n"));

    [Fact]
    public void EmptyFileIsServersMissing() => Assert.Contains("servers", Fail(string.Empty));

    [Fact]
    public void TwoServersRejected()
    {
        var one = Minimal.Replace("servers:\n", string.Empty, StringComparison.Ordinal);
        Assert.Contains("only one", Fail("servers:\n" + one + "\n" + one));
    }

    [Fact]
    public void UnknownFieldRejected() => Assert.Contains("lisen_port", Fail("watcher:\n  lisen_port: 1\n" + Minimal));

    [Theory]
    [InlineData("0", "watcher.listen_port")]
    [InlineData("70000", "watcher.listen_port")]
    public void BadListenPort(string port, string field) =>
        Assert.Contains(field, Fail(Minimal + $"\nwatcher:\n  listen_port: {port}\n"));

    [Theory]
    [InlineData("0")]
    [InlineData("70000")]
    public void BadWebPort(string port) =>
        Assert.Contains("web.port", Fail(Minimal + $"\nweb:\n  port: {port}\n"));

    [Fact]
    public void BadListenAddress() => Assert.Contains("watcher.listen_address", Fail(Minimal + "\nwatcher:\n  listen_address: nope\n"));

    [Fact]
    public void UpdateRepoMustBeOwnerSlashName()
    {
        Assert.Contains("update.repo", Fail(Minimal + "\nupdate:\n  repo: \"a/b/../c\"\n"));
        Assert.Equal("me/fork", ConfigLoader.Parse(Minimal + "\nupdate:\n  repo: me/fork\n", Env()).Update.Repo);
        Assert.True(ConfigLoader.Parse(Minimal + "\nupdate:\n  repo: me/fork\n", Env()).Update.Auto);
        Assert.False(ConfigLoader.Parse(Minimal + "\nupdate:\n  auto: false\n", Env()).Update.Auto);
    }

    [Fact]
    public void BadRateLimit() => Assert.Contains("max_per_minute", Fail(Minimal + "\nwatcher:\n  rate_limit:\n    max_per_minute: 0\n"));

    [Theory]
    [InlineData("mac: \"\"", "mac is missing")]
    [InlineData("mac: \"AA:BB\"", "not a MAC")]
    [InlineData("mac: \"ZZ:BB:CC:DD:EE:FF\"", "not a MAC")]
    [InlineData("ip: \"\"", "ip is missing")]
    [InlineData("ip: \"999.1.1.1\"", "not an IP")]
    [InlineData("mc_port: 0", "mc_port")]
    [InlineData("container_name: \"a b; rm\"", "container name")]
    [InlineData("container_name: \"\"", "container name")]
    public void BadServerField(string line, string expected)
    {
        var yaml = $"servers:\n  - mac: \"AA:BB:CC:DD:EE:FF\"\n    ip: \"192.168.1.50\"\n    ssh:\n      user: me\n    {line}\n";
        Assert.Contains(expected, Fail(yaml));
    }

    [Fact]
    public void MissingSshUser() =>
        Assert.Contains("ssh.user", Fail("servers:\n  - mac: \"AA:BB:CC:DD:EE:FF\"\n    ip: \"192.168.1.50\"\n"));

    [Fact]
    public void BadStrictHostKey() => Assert.Contains("strict_host_key", Fail(Minimal.Replace("user: me", "user: me\n      strict_host_key: maybe", StringComparison.Ordinal)));

    [Fact]
    public void WolModeNormalizedAndChecked()
    {
        var ok = ConfigLoader.Parse(Minimal.Replace("ip:", "wol: {mode: UNICAST}\n    ip:", StringComparison.Ordinal), Env());
        Assert.Equal("unicast", ok.Servers[0].Wol.Mode);
        Assert.Contains("wol.mode", Fail(Minimal.Replace("ip:", "wol: {mode: pigeon}\n    ip:", StringComparison.Ordinal)));
        Assert.Contains("broadcast_address", Fail(Minimal.Replace("ip:", "wol: {broadcast_address: x}\n    ip:", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("boot: 0", "timeouts.boot")]
    [InlineData("mc_ready: 0", "timeouts.mc_ready")]
    [InlineData("boot_cooldown: 0", "boot_cooldown")]
    [InlineData("boot_failure_backoff: 0", "boot_failure_backoff")]
    [InlineData("boot_max_backoff: 5", "boot_max_backoff")]
    public void BadTimeouts(string line, string expected) =>
        Assert.Contains(expected, Fail(Minimal.Replace("ip:", "timeouts: {" + line + "}\n    ip:", StringComparison.Ordinal)));

    [Fact]
    public void BadMotd()
    {
        Assert.Contains("motd.sleeping", Fail(Minimal.Replace("ip:", "motd: {sleeping: \"{nope\"}\n    ip:", StringComparison.Ordinal)));
        Assert.Contains("motd.online", Fail(Minimal.Replace("ip:", "motd: {online: \"{nope\"}\n    ip:", StringComparison.Ordinal)));
        Assert.Contains("max_players", Fail(Minimal.Replace("ip:", "motd: {max_players: -1}\n    ip:", StringComparison.Ordinal)));
    }

    [Fact]
    public void WaitForBackupDefaultsOnAndReadsOff()
    {
        Assert.True(ConfigLoader.Parse(Minimal, Env()).Servers[0].Sleep.WaitForBackup);
        Assert.False(ConfigLoader.Parse(Minimal.Replace("ip:", "sleep: {wait_for_backup: false}\n    ip:", StringComparison.Ordinal), Env()).Servers[0].Sleep.WaitForBackup);
    }

    [Fact]
    public void BadSleep()
    {
        Assert.Contains("sleep.mode", Fail(Minimal.Replace("ip:", "sleep: {mode: nap}\n    ip:", StringComparison.Ordinal)));
        Assert.Contains("idle_minutes", Fail(Minimal.Replace("ip:", "sleep: {idle_minutes: 0}\n    ip:", StringComparison.Ordinal)));
        Assert.Contains("min_percent", Fail(Minimal.Replace("ip:", "disk: {min_percent: 101}\n    ip:", StringComparison.Ordinal)));
        Assert.Contains("min_gb", Fail(Minimal.Replace("ip:", "disk: {min_gb: -1}\n    ip:", StringComparison.Ordinal)));
    }

    [Fact]
    public void ScheduleValid()
    {
        var c = ConfigLoader.Parse(
            Minimal.Replace("ip:", "schedules:\n      - {mode: OFF, days: [Mon, fri], from: \"23:00\", to: \"06:00\"}\n    ip:", StringComparison.Ordinal),
            Env());
        var s = c.Servers[0].Schedules.Single();
        Assert.Equal("off", s.Mode);
        Assert.Equal<string>(["mon", "fri"], s.Days);
    }

    [Theory]
    [InlineData("{mode: maybe, from: \"1:00\", to: \"2:00\"}", "schedules[0].mode")]
    [InlineData("{mode: on, days: [funday], from: \"01:00\", to: \"02:00\"}", "days")]
    [InlineData("{mode: on, from: \"25:00\", to: \"02:00\"}", "schedules[0].from")]
    [InlineData("{mode: on, from: \"01:00\", to: \"soon\"}", "schedules[0].to")]
    [InlineData("{mode: on, from: \"01:00\", to: \"01:00\"}", "empty")]
    public void BadSchedule(string entry, string expected) =>
        Assert.Contains(expected, Fail(Minimal.Replace("ip:", $"schedules:\n      - {entry}\n    ip:", StringComparison.Ordinal)));

    [Fact]
    public void SecondWindowOfSameModeFails()
    {
        var two = "schedules:\n      - {mode: off, from: \"01:00\", to: \"02:00\"}\n      - {mode: OFF, from: \"05:00\", to: \"06:00\"}\n    ip:";
        Assert.Contains("schedules[1]", Fail(Minimal.Replace("ip:", two, StringComparison.Ordinal)));
        var onOff = "schedules:\n      - {mode: off, from: \"01:00\", to: \"02:00\"}\n      - {mode: on, from: \"05:00\", to: \"06:00\"}\n    ip:";
        Assert.Equal(2, ConfigLoader.Parse(Minimal.Replace("ip:", onOff, StringComparison.Ordinal), Env()).Servers[0].Schedules.Count);
    }

    [Fact]
    public void BadWakeBlacklistName() =>
        Assert.Contains("wake_blacklist", Fail(Minimal.Replace("ip:", "wake_blacklist: [\"way_too_long_name_x\"]\n    ip:", StringComparison.Ordinal)));

    [Fact]
    public void BadWakeListName() =>
        Assert.Contains("wake_list", Fail(Minimal.Replace("ip:", "wake_list: [\"way_too_long_name_x\"]\n    ip:", StringComparison.Ordinal)));

    [Fact]
    public void DuckDnsRules()
    {
        Assert.Contains("duckdns", Fail(With("duckdns:\n  enabled: true\n")));
        Assert.Contains("dot", Fail(With("duckdns:\n  enabled: true\n  domain: a.duckdns.org\n  token: t\n")));
        Assert.Contains("update_interval_hours", Fail(With("duckdns:\n  enabled: true\n  domain: a\n  token: t\n  update_interval_hours: 0\n")));
    }

    [Fact]
    public void ControlSocketPathMustFitSunPath()
    {
        Assert.Contains("control.socket", Fail(With("control:\n  socket: /" + new string('a', 120) + "\n")));
        ConfigLoader.Parse(With("control:\n  socket: /run/mcwod/mcwod.sock\n"), Env());
    }

    [Fact]
    public void DuckDnsDoesNotFillHostnameFilter()
    {
        var c = ConfigLoader.Parse(With("duckdns:\n  enabled: true\n  domain: example\n  token: t\n"), Env());
        Assert.Empty(c.Watcher.AllowedHostnames);
        var own = ConfigLoader.Parse(With("watcher:\n  allowed_hostnames: [mc.example.org]\nduckdns:\n  enabled: true\n  domain: example\n  token: t\n"), Env());
        Assert.Equal<string>(["mc.example.org"], own.Watcher.AllowedHostnames);
    }

    [Fact]
    public void WebhookRules()
    {
        var ok = ConfigLoader.Parse(With("webhooks:\n  - url: https://hooks.example.test/x\n    format: NTFY\n    events: [server_online]\n    fields: [ip]\n"), Env());
        Assert.Equal("ntfy", ok.Webhooks[0].Format);
        Assert.Equal("emoji", ok.Webhooks[0].Style);
        var noUrl = Fail(With("webhooks:\n  - format: json\n"));
        Assert.Contains("webhooks[0].url", noUrl);
        var badUrl = Fail(With("webhooks:\n  - url: ftp://secret.example.test/TOKEN123\n"));
        Assert.DoesNotContain("TOKEN123", badUrl, StringComparison.Ordinal);
        Assert.Contains("webhooks[0].format", Fail(With("webhooks:\n  - url: http://h.example.test\n    format: slack\n")));
        Assert.Contains("\"nope\"", Fail(With("webhooks:\n  - url: http://h.example.test\n    events: [nope]\n")));
        Assert.Contains("\"nope\"", Fail(With("webhooks:\n  - url: http://h.example.test\n    fields: [nope]\n")));
        Assert.Contains("webhooks[0].players", Fail(With("webhooks:\n  - url: http://h.example.test\n    players: [\"bad name\"]\n")));
        ConfigLoader.Parse(With("webhooks:\n  - url: http://h.example.test\n    players: [Kedos_1]\n"), Env());
    }

    [Fact]
    public void TransferRules()
    {
        Assert.Contains("transfer.port", Fail(With("transfer:\n  host: h\n  port: 0\n")));
        ConfigLoader.Parse(With("transfer:\n  port: 0\n"), Env());
        Assert.Contains("local_networks", Fail(With("transfer:\n  local_networks: [\"not a net\"]\n")));
        Assert.DoesNotContain("transfer:\n  enabled", ConfigFile.ToYaml(ConfigLoader.Parse(Minimal, Env())), StringComparison.Ordinal);
        Assert.True(ConfigLoader.Parse(With("transfer:\n  enabled: true\n  local_networks: []\n"), Env()).Transfer.OldEnabled);
        ConfigLoader.Parse(With("transfer:\n  host: h\n  local_networks: [\"10.0.0.0/8\"]\n"), Env());
    }

    [Fact]
    public void EnvOverridesYaml()
    {
        var c = ConfigLoader.Parse(
            Minimal,
            Env(
                ("MCWOD_SERVER_MAC", "11:22:33:44:55:66"),
                ("MCWOD_SERVER_SSH_USER", "other"),
                ("MCWOD_WATCHER_LISTEN_PORT", "25570"),
                ("MCWOD_WATCHER_RATE_LIMIT_ENABLED", "false"),
                ("MCWOD_SERVER_TIMEOUTS_BOOT", "90"),
                ("MCWOD_SERVER_WAKE_LIST", "SparkofPhoenix, MrMoregame,Paluten"),
                ("MCWOD_SERVER_WAKE_BLACKLIST", "Zombey,Dner"),
                ("MCWOD_TRANSFER_LOCAL_NETWORKS", "10.0.0.0/8 192.168.0.0/16")));
        Assert.Equal("11:22:33:44:55:66", c.Servers[0].Mac);
        Assert.Equal("other", c.Servers[0].Ssh.User);
        Assert.Equal(25570, c.Watcher.ListenPort);
        Assert.False(c.Watcher.RateLimit.Enabled);
        Assert.Equal(90, c.Servers[0].Timeouts.Boot);
        Assert.Equal<string>(["SparkofPhoenix", "MrMoregame", "Paluten"], c.Servers[0].WakeList);
        Assert.Equal<string>(["Zombey", "Dner"], c.Servers[0].WakeBlacklist);
        Assert.Equal(2, c.Transfer.LocalNetworks.Count);
    }

    [Fact]
    public void EnvAloneCanDescribeTheServer()
    {
        var c = ConfigLoader.Parse(
            string.Empty,
            Env(("MCWOD_SERVER_MAC", "AA:BB:CC:DD:EE:FF"), ("MCWOD_SERVER_IP", "192.168.1.50"), ("MCWOD_SERVER_SSH_USER", "me")));
        Assert.Equal("192.168.1.50", c.Servers.Single().Ip);
    }

    [Fact]
    public void EnvBadValueNamesTheVar()
    {
        Assert.Contains("MCWOD_WATCHER_LISTEN_PORT", Fail(Minimal, Env(("MCWOD_WATCHER_LISTEN_PORT", "abc"))));
        Assert.Contains("MCWOD_DUCKDNS_ENABLED", Fail(Minimal, Env(("MCWOD_DUCKDNS_ENABLED", "yes"))));
    }

    [Fact]
    public void EnvValueIsStillValidated() =>
        Assert.Contains("watcher.listen_port", Fail(Minimal, Env(("MCWOD_WATCHER_LISTEN_PORT", "0"))));

    [Fact]
    public void ExampleConfigIsValid()
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "config.example.yml")))
        {
            dir = Path.GetDirectoryName(dir) ?? throw new FileNotFoundException("config.example.yml");
        }

        var c = ConfigLoader.Load(Path.Combine(dir, "config.example.yml"), Env());
        Assert.Single(c.Servers);
    }

    [Fact]
    public void InstalledConfigIsTheLastResort()
    {
        var dir = Directory.CreateTempSubdirectory("mcwod-find").FullName;
        var installed = Path.Combine(dir, "installed.yml");
        var own = Path.Combine(dir, "own.yml");
        try
        {
            Assert.Contains(installed, Assert.Throws<ConfigException>(() => ConfigLoader.FindPath(Env(), installed)).Message);
            File.WriteAllText(installed, Minimal);
            File.WriteAllText(own, Minimal);

            // sudo: no MCWOD_CONFIG, other folder
            Assert.Equal(installed, ConfigLoader.FindPath(Env(), installed));
            Assert.Equal(own, ConfigLoader.FindPath(Env(("MCWOD_CONFIG", own)), installed));
            Assert.Throws<ConfigException>(() => ConfigLoader.FindPath(Env()));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void LoadAndFindPath()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mcwod-{Guid.NewGuid():N}.yml");
        File.WriteAllText(path, Minimal);
        try
        {
            Assert.Equal(path, ConfigLoader.FindPath(Env(("MCWOD_CONFIG", path))));
            Assert.Single(ConfigLoader.Load(path, Env()).Servers);
        }
        finally
        {
            File.Delete(path);
        }

        Assert.Contains("cannot read", Assert.Throws<ConfigException>(() => ConfigLoader.Load(path, Env())).Message);
    }

    private static Func<string, string?> Env(params (string, string)[] vars)
    {
        var d = vars.ToDictionary(v => v.Item1, v => v.Item2);
        return k => d.GetValueOrDefault(k);
    }

    private static string Fail(string yaml, Func<string, string?>? env = null) =>
        Assert.Throws<ConfigException>(() => ConfigLoader.Parse(yaml, env ?? Env())).Message;

    // swaps one line of Minimal-like yaml in
    private static string With(string extra) => Minimal + "\n" + extra;
}
