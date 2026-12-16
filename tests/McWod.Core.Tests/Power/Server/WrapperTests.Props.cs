namespace McWod.Core.Tests.Power.Server;

// props and compose settings
public sealed partial class WrapperTests
{
    [Theory]
    [InlineData("difficulty hard", "difficulty=hard")]
    [InlineData("online-mode false", "online-mode=false")]
    [InlineData("max-players 1000", "max-players=1000")]
    [InlineData("view-distance 32", "view-distance=32")]
    [InlineData("prevent-proxy-connections true", "prevent-proxy-connections=true")]
    [InlineData("max-tick-time -1", "max-tick-time=-1")]
    [InlineData("pause-when-empty-seconds 0", "pause-when-empty-seconds=0")]
    [InlineData("level-seed -42", "level-seed=-42")]
    [InlineData("level-type minecraft:flat", "level-type=minecraft:flat")]
    [InlineData("generate-structures false", "generate-structures=false")]
    [InlineData("op-permission-level 4", "op-permission-level=4")]
    [InlineData("player-idle-timeout 30", "player-idle-timeout=30")]
    [InlineData("enable-query true", "enable-query=true")]
    [InlineData("accepts-transfers false", "accepts-transfers=false")]
    [InlineData("resource-pack https://example.org/p.zip?a=1&b=2", "resource-pack=https://example.org/p.zip?a=1&b=2")]
    [InlineData("resource-pack", "resource-pack=")]
    [InlineData("require-resource-pack true", "require-resource-pack=true")]
    [InlineData("resource-pack-sha1 0123456789abcdef0123456789abcdef01234567", "resource-pack-sha1=0123456789abcdef0123456789abcdef01234567")]
    [InlineData("resource-pack-sha1", "resource-pack-sha1=")]
    [InlineData("motd Dner's world & co / 2", "motd=Dner's world & co / 2")]
    [InlineData("motd \\u00A77Sleeping", "motd=\\u00A77Sleeping")]
    public void PropsSetKnownKeys(string args, string line)
    {
        World("world");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "motd=old\ndifficulty=easy\n");
        Assert.Equal(0, Run("props-set " + args, "false").Code);
        Assert.Contains(line + "\n", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
        Assert.Equal(1, File.ReadAllLines(Path.Combine(Data, "server.properties")).Count(l => l.StartsWith(line.Split('=')[0] + "=", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("props-set level-name x")]
    [InlineData("props-set rcon.password x")]
    [InlineData("props-set difficulty insane")]
    [InlineData("props-set max-players 0")]
    [InlineData("props-set max-players 007")]
    [InlineData("props-set view-distance 33")]
    [InlineData("props-set pvp yes")]
    [InlineData("props-set motd a\\nb")]
    [InlineData("props-set motd Gr\u00fc\u00dfe")]
    [InlineData("props-set motd")]
    [InlineData("props-set enable-rcon false")]
    [InlineData("props-set log-ips false")]
    [InlineData("props-set max-tick-time -2")]
    [InlineData("props-set level-type buffet")]
    [InlineData("props-set op-permission-level 5")]
    [InlineData("props-set player-idle-timeout -1")]
    [InlineData("props-set pvp")]
    [InlineData("props-set resource-pack ftp://example.org/p.zip")]
    [InlineData("props-set resource-pack-sha1 xyz")]
    [InlineData("props-set require-resource-pack yes")]
    [InlineData("props-set resource-pack https://example.org/a b")]
    [InlineData("props-set resource-pack https://example.org/a\\b")]
    public void PropsSetRejects(string cmd)
    {
        World("world");
        Assert.Equal(2, Run(cmd, "false").Code);
        Assert.False(File.Exists(Path.Combine(Data, "server.properties")));
    }

    [Theory]
    [InlineData("level-seed 7", "new worlds only")]
    [InlineData("level-type flat", "new worlds only")]
    [InlineData("generate-structures true", "new worlds only")]
    [InlineData("view-distance 8", "next start")]
    public void PropsSetSaysWhenItApplies(string args, string text)
    {
        World("world");
        Assert.Contains(text, Run("props-set " + args, "false").Out, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("on", null, "proxies:\n  proxy-protocol: true\n")]
    [InlineData("off", "proxies:\n  proxy-protocol: true\nother: 1\n", "proxies:\n  proxy-protocol: false\nother: 1\n")]
    [InlineData("on", "proxies: {}\nother: 1\n", "proxies:\n  proxy-protocol: true\nother: 1\n")]
    [InlineData("on", "proxies:\n  velocity:\n    enabled: false\n", "proxies:\n  proxy-protocol: true\n  velocity:\n    enabled: false\n")]
    public void ProxyProtocolWritesPaperGlobalOnce(string mode, string? before, string after)
    {
        World("world");
        var pg = Path.Combine(Data, "config", "paper-global.yml");
        Directory.CreateDirectory(Path.GetDirectoryName(pg)!);
        if (before is not null)
        {
            File.WriteAllText(pg, before);
        }

        // compose knows the type, so a missing file is made
        var (code, o, _) = Run("proxy-protocol " + mode, "false", Env("MC_BACKEND=compose\n"));

        Assert.Equal(0, code);
        Assert.Contains("applies on next start", o, StringComparison.Ordinal);
        Assert.Equal(after, File.ReadAllText(pg));
    }

    [Theory]
    [InlineData("on", "settings:\n  proxy-protocol: false\n  a: 1\n", null, "settings:\n  proxy-protocol: true\n  a: 1\n", null)]
    [InlineData("on", "settings:\n  a: 1\nworld-settings: {}\n", "proxies:\n  proxy-protocol: false\n", "settings:\n  proxy-protocol: true\n  a: 1\nworld-settings: {}\n", null)]
    [InlineData("on", "a: 1\n", "proxies:\n  proxy-protocol: false\nb: 1\n", "a: 1\nsettings:\n  proxy-protocol: true\n", "proxies:\n  proxy-protocol: true\nb: 1\n")]
    [InlineData("off", "settings:\n  proxy-protocol: true\n", "proxies:\n  proxy-protocol: true\nb: 1\n", "settings:\n  proxy-protocol: false\n", "proxies:\n  proxy-protocol: false\nb: 1\n")]
    [InlineData("off", null, null, null, null)]
    public void ProxyProtocolGoesIntoTheOldPaperYmlToo(string mode, string? old, string? global, string? oldAfter, string? globalAfter)
    {
        World("world");
        var py = Path.Combine(Data, "paper.yml");
        var pg = Path.Combine(Data, "config", "paper-global.yml");
        Directory.CreateDirectory(Path.GetDirectoryName(pg)!);
        foreach (var (path, text) in new[] { (py, old), (pg, global) })
        {
            if (text is not null)
            {
                File.WriteAllText(path, text);
            }
        }

        Assert.Equal(0, Run("proxy-protocol " + mode, "false", Env("MC_BACKEND=compose\n")).Code);

        // a missing paper-global.yml is left to Paper, it imports paper.yml only then
        Assert.Equal(oldAfter, File.Exists(py) ? File.ReadAllText(py) : null);
        Assert.Equal(globalAfter, File.Exists(pg) ? File.ReadAllText(pg) : null);
    }

    [Fact]
    public void ProxyProtocolSaysOffWithoutPaperConfig()
    {
        World("world");
        Assert.Contains("proxy-protocol off, not Paper", Run("proxy-protocol on", "false").Out, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Data, "config", "paper-global.yml")));
    }

    [Fact]
    public void PropsGetOnlyKnownKeys()
    {
        World("world");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "rcon.password=secret\npvp=true\nlevel-name=world\n");
        var o = Run("props-get", "false").Out;
        Assert.Contains("pvp=true", o, StringComparison.Ordinal);
        Assert.Contains("level-name=world", o, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", o, StringComparison.Ordinal);
    }

    [Fact]
    public void PropsGetListsTheWorldsWithTheOneNotStartedYet()
    {
        World("a");
        World("a_nether");
        World("b");
        Directory.CreateDirectory(Path.Combine(Data, "plugins"));
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=fresh\n");
        Assert.Contains("worlds=a b fresh\n", Run("props-get", "false").Out, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("max-players=50", 0)]
    [InlineData("accepts-transfers=true", 0)]
    [InlineData("accepts-transfers=yes", 2)]
    [InlineData("resource-pack=", 0)]
    [InlineData("resource-pack=https://example.org/p.zip?a=1", 0)]
    [InlineData("max-players=5000", 2)]
    [InlineData("max-players", 2)]
    [InlineData("rcon.password=x", 2)]
    public void PropsCheckOnlySaysIfItIsAllowed(string pair, int code)
    {
        World("world");
        Assert.Equal(code, Run("props-check " + pair, "false").Code);
        Assert.False(File.Exists(Path.Combine(Data, "server.properties")));
    }

    [Fact]
    public void ContainerSettingsNeedCompose()
    {
        var (code, _, err) = Run("set-version 1.21.4", "false");
        Assert.Equal(1, code);
        Assert.Contains("not supported with backend docker", err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("set-version 1.21.4", "MC_VERSION=1.21.4")]
    [InlineData("set-version 26.1", "MC_VERSION=26.1")]
    [InlineData("set-version 1.21-pre1", "MC_VERSION=1.21-pre1")]
    [InlineData("set-version 24w14a", "MC_VERSION=24w14a")]
    [InlineData("set-version 26.1-snapshot-1", "MC_VERSION=26.1-snapshot-1")]
    [InlineData("set-ram 8G", "MC_MEMORY=8G")]
    [InlineData("set-type FABRIC", "MC_MODRINTH_PROJECTS=no-chat-reports?")]
    [InlineData("set-type VANILLA", "MC_MODRINTH_PROJECTS=\n")]
    [InlineData("set-chat-reports on", "MC_ENFORCE_SECURE_PROFILE=TRUE\nMC_MODRINTH_PROJECTS=\n")]
    public void ComposeSettingsGoToEnv(string cmd, string expected)
    {
        var w = Env("MC_BACKEND=compose\nMC_TYPE=PAPER\n");
        Assert.Equal(0, Run(cmd, "false", w).Code);
        Assert.Contains(expected, File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ParallelEnvWritesLoseNothing()
    {
        // version change runs in the background while ram etc. are written
        var w = Env("MC_BACKEND=compose\nMC_TYPE=PAPER\nRCON_PASSWORD=x\n");
        var cmds = new[] { "set-version 1.21.4", "set-ram 8G", "set-chat-reports on", "set-type FABRIC" };
        for (var round = 0; round < 5; round++)
        {
            await Task.WhenAll(cmds.Select(c => Task.Run(() => Run(c, "false", w))));
        }

        var env = File.ReadAllText(Path.Combine(dir, ".env"));
        foreach (var expected in new[] { "MC_VERSION=1.21.4\n", "MC_MEMORY=8G\n", "MC_TYPE=FABRIC\n", "MC_ENFORCE_SECURE_PROFILE=TRUE\n", "RCON_PASSWORD=x\n" })
        {
            Assert.Contains(expected, env, StringComparison.Ordinal);
        }

        Assert.Equal([".env", ".env.lock"], Directory.GetFiles(dir, ".env*").Select(Path.GetFileName).Order());
    }

    [Fact]
    public void ChatReportsOffPicksModForType()
    {
        var w = Env("MC_BACKEND=compose\nMC_TYPE=FORGE\nMC_ENFORCE_SECURE_PROFILE=TRUE\n");
        Run("set-chat-reports off", "false", w);
        var env = File.ReadAllText(Path.Combine(dir, ".env"));
        Assert.Contains("MC_ENFORCE_SECURE_PROFILE=FALSE", env, StringComparison.Ordinal);
        Assert.Contains("MC_MODRINTH_PROJECTS=no-chat-reports?", env, StringComparison.Ordinal);

        // chat reports on: type change leaves the mods off
        Run("set-chat-reports on", "false", w);
        Run("set-type PAPER", "false", w);
        Assert.Contains("MC_MODRINTH_PROJECTS=\n", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
    }

    [Fact]
    public void EndSwitchEditsBukkitYml()
    {
        World("world");
        var bk = Path.Combine(Data, "bukkit.yml");
        Assert.Equal(1, Run("end-set off", "false").Code);

        File.WriteAllText(bk, "settings:\n  allow-end: true\n  connection-throttle: 4000\n");
        Assert.Equal(0, Run("end-set off", "false").Code);
        Assert.Equal("settings:\n  allow-end: false\n  connection-throttle: 4000\n", File.ReadAllText(bk));
        Assert.Contains("allow-end=false", Run("props-get", "false").Out, StringComparison.Ordinal);

        File.WriteAllText(bk, "settings:\n  connection-throttle: 4000\nspawn-limits:\n  monsters: 70\n");
        Run("end-set on", "false");
        Assert.Equal("settings:\n  allow-end: true\n  connection-throttle: 4000\nspawn-limits:\n  monsters: 70\n", File.ReadAllText(bk));
        Assert.Equal(2, Run("end-set maybe", "false").Code);
    }

    [Fact]
    public void EndSwitchNeedsPaperOnCompose()
    {
        World("world");
        var vanilla = Env("MC_BACKEND=compose\nMC_TYPE=VANILLA\nMC_DATA_DIR=" + Data + "\n");
        Assert.Contains("only Paper", Run("end-set off", "false", vanilla).Err, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Data, "bukkit.yml")));

        // Paper before its first start: file is made
        var paper = Env("MC_BACKEND=compose\nMC_TYPE=PAPER\nMC_DATA_DIR=" + Data + "\n");
        Assert.Equal(0, Run("end-set off", "false", paper).Code);
        Assert.Equal("settings:\n  allow-end: false\n", File.ReadAllText(Path.Combine(Data, "bukkit.yml")));
    }

    [Fact]
    public void ChatReportsWithoutComposeOnlyTouchProperties()
    {
        World("world");
        var (code, o, _) = Run("set-chat-reports off", "false");
        Assert.Equal(0, code);
        Assert.Contains("chat mods need backend compose", o, StringComparison.Ordinal);
        Assert.Contains("enforce-secure-profile=false", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
    }

    [Fact]
    public void NewPropsFileStartsWithWhitelistOff()
    {
        World("world");
        Assert.Equal(0, Run("world-create new", "false").Code);
        Assert.StartsWith("white-list=false\n", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
    }

    [Fact]
    public void ExistingWhitelistValueIsKept()
    {
        World("world");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "white-list=true\n");
        Assert.Equal(0, Run("props-set pvp true", "false").Code);
        Assert.Equal("white-list=true\npvp=true\n", File.ReadAllText(Path.Combine(Data, "server.properties")));
    }

    [Theory]
    [InlineData("set-version 1.21;id")]
    [InlineData("set-version latest")]
    [InlineData("set-version 26.1-snapshot-")]
    [InlineData("set-type BUKKIT")]
    [InlineData("set-ram 4096")]
    [InlineData("set-ram 0G")]
    [InlineData("set-chat-reports maybe")]
    public void ComposeSettingsRejectBadValues(string cmd) =>
        Assert.Equal(2, Run(cmd, "false", Env("MC_BACKEND=compose\n")).Code);
}
