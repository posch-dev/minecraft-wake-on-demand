using McWod.Core;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Minecraft.Server;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class GameplayTests
{
    [Theory]
    [InlineData("pvp", "1.21.8", false, "pvp")]
    [InlineData("pvp", "1.21.9", true, "pvp")]
    [InlineData("spawn-monsters", "1.21.10", true, "spawnMonsters")]
    [InlineData("spawn-monsters", "1.21.11", true, "spawn_monsters")]
    [InlineData("enable-command-block", "1.20.4", false, "enable-command-block")]
    [InlineData("enable-command-block", "1.21.9", true, "commandBlocksEnabled")]
    [InlineData("enable-command-block", "1.21.11", true, "command_blocks_work")]
    [InlineData("allow-nether", "26.1", true, "allow_entering_nether_using_portals")]
    [InlineData("allow-flight", "1.21.11", false, "allow-flight")]
    [InlineData("players-sleeping-percentage", "1.21.4", true, "playersSleepingPercentage")]
    [InlineData("spawn-phantoms", "1.21.4", true, "doInsomnia")]
    [InlineData("spawn-phantoms", "1.21.11", true, "spawn_phantoms")]
    [InlineData("fire-tick", "1.21.4", true, "doFireTick")]
    [InlineData("fire-tick", "1.21.11", true, "fire_spread_radius_around_player")]
    [InlineData("fire-spread-radius", "1.21.11", true, "fire_spread_radius_around_player")]
    [InlineData("keep-inventory", "1.21.4", true, "keepInventory")]
    [InlineData("mob-griefing", "1.21.11", true, "mob_griefing")]
    public void VersionSwitch(string key, string version, bool rule, string name) =>
        Assert.Equal(new GameplayTarget(rule, name), Gameplay.Resolve(key, Version.Parse(version)));

    [Theory]
    [InlineData("players-sleeping-percentage", "1.16.5")]
    [InlineData("spawn-phantoms", "1.14.4")]
    [InlineData("fire-spread-radius", "1.21.10")]
    public void MissingInOldVersions(string key, string version) =>
        Assert.Null(Gameplay.Resolve(key, Version.Parse(version)));

    [Theory]
    [InlineData("pvp", "false", true)]
    [InlineData("pvp", "False", false)]
    [InlineData("pvp", "1", false)]
    [InlineData("players-sleeping-percentage", "100", true)]
    [InlineData("players-sleeping-percentage", "101", false)]
    [InlineData("fire-spread-radius", "-1", true)]
    [InlineData("fire-spread-radius", "-2", false)]
    [InlineData("level-name", "x", false)]
    public void ValueChecks(string key, string value, bool ok) => Assert.Equal(ok, Gameplay.IsValid(key, value));

    [Fact]
    public async Task OldServerGoesToProps()
    {
        var ssh = new FakeSshRunner("pvp set");
        var admin = new ServerAdmin(ssh, new FakeBackend());
        await admin.Gameplay.SetAsync("pvp", "false", "1.20.4", true);
        Assert.Equal(["props-get", "props-set pvp false"], ssh.Sent);
    }

    [Fact]
    public async Task NewServerGoesToRcon()
    {
        var ssh = new FakeSshRunner();
        var rcon = new FakeBackend { OnRcon = () => "Gamerule pvp is now set to: false" };
        Assert.Equal("pvp set", await new ServerAdmin(ssh, rcon).Gameplay.SetAsync("pvp", "false", "1.21.9", true));
        Assert.Equal(["gamerule pvp false"], rcon.RconCommands);
        Assert.DoesNotContain(ssh.Sent, c => c.StartsWith("props-set", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Game rule pvp is now set to false")]
    [InlineData("Game rule pvp is already set to false")]
    public async Task Rule263AnswersCountAsSet(string reply)
    {
        var rcon = new FakeBackend { OnRcon = () => reply };
        Assert.Equal("pvp set", await new ServerAdmin(new FakeSshRunner(), rcon).Gameplay.SetAsync("pvp", "false", "26.3", true));
    }

    [Fact]
    public async Task Rule263QueryHasNoColon()
    {
        var rcon = new FakeBackend { OnRcon = () => "Game rule players_sleeping_percentage is currently set to 0" };
        var admin = new ServerAdmin(new FakeSshRunner("env.VERSION=26.3\n"), rcon);
        var (values, _) = await admin.Gameplay.ReadAsync("26.3", true);
        Assert.Equal("0", values["players-sleeping-percentage"]);
    }

    [Fact]
    public async Task FireTickIsRadiusOnNewServer()
    {
        var rcon = new FakeBackend { OnRcon = () => "now set to" };
        await new ServerAdmin(new FakeSshRunner(), rcon).Gameplay.SetAsync("fire-tick", "false", "1.21.11", true);
        Assert.Equal(["gamerule fire_spread_radius_around_player 0"], rcon.RconCommands);
    }

    [Fact]
    public async Task VersionFromEnvWhenUnknown()
    {
        var ssh = new FakeSshRunner("motd=x\nenv.VERSION=1.21.11\n");
        var rcon = new FakeBackend { OnRcon = () => "now set to" };
        await new ServerAdmin(ssh, rcon).Gameplay.SetAsync("keep-inventory", "true", null, true);
        Assert.Equal(["gamerule keep_inventory true"], rcon.RconCommands);
        await Assert.ThrowsAsync<BackendException>(() => new ServerAdmin(new FakeSshRunner("env.VERSION=LATEST\n"), rcon).Gameplay.SetAsync("pvp", "true", "LATEST", true));
    }

    [Fact]
    public async Task RejectsBadAndMissing()
    {
        var rcon = new FakeBackend();
        var admin = new ServerAdmin(new FakeSshRunner(), rcon);
        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetAsync("pvp", "maybe", "1.21.9", true));
        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetAsync("level-name", "x", "1.21.9", true));
        var e = await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetAsync("spawn-phantoms", "false", "1.14.4", true));
        Assert.Contains("not available", e.Message, StringComparison.Ordinal);
        Assert.Empty(rcon.RconCommands);
    }

    [Fact]
    public async Task RconErrorThrows()
    {
        var rcon = new FakeBackend { OnRcon = () => "Unknown or incomplete command" };
        await Assert.ThrowsAsync<BackendException>(() => new ServerAdmin(new FakeSshRunner(), rcon).Gameplay.SetAsync("pvp", "true", "1.21.9", true));
    }

    [Fact]
    public async Task OfflineSavesThenApplies()
    {
        var file = Path.Combine(Directory.CreateTempSubdirectory("mcwod-gp").FullName, "gameplay.json");
        var rcon = new FakeBackend { OnRcon = () => "now set to" };
        var admin = new ServerAdmin(new FakeSshRunner(), rcon, new PendingGameplay(file));
        Assert.Contains("next start", await admin.Gameplay.SetAsync("keep-inventory", "true", "1.21.4", false), StringComparison.Ordinal);
        Assert.Empty(rcon.RconCommands);

        // survives a restart of McWOD
        admin = new ServerAdmin(new FakeSshRunner(), rcon, new PendingGameplay(file));
        await admin.ApplyPendingAsync("1.21.4");
        Assert.Equal(["gamerule keepInventory true"], Set(rcon));
        Assert.Equal("true", new PendingGameplay(file).All["seen:world/keep-inventory"]);

        // nothing waits anymore
        await admin.ApplyPendingAsync("1.21.4");
        Assert.Single(Set(rcon));
        Directory.Delete(Path.GetDirectoryName(file)!, true);
    }

    [Theory]
    [InlineData("difficulty=hard\n", true)]
    [InlineData("difficulty=3\n", false)]
    [InlineData("pvp=true\n", false)]
    public async Task StartSetsTheDifficultyInTheWorld(string props, bool sent)
    {
        var rcon = new FakeBackend { OnRcon = () => "set to: true" };
        await new ServerAdmin(new FakeSshRunner(props), rcon, new PendingGameplay(null)).ApplyPendingAsync("1.21.4");
        Assert.Equal(sent ? ["difficulty hard"] : [], rcon.RconCommands.Where(c => c.StartsWith("difficulty", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task FailedApplyKeepsPending()
    {
        var pending = new PendingGameplay(null);
        var rcon = new FakeBackend { RconError = new BackendException("down") };
        var admin = new ServerAdmin(new FakeSshRunner(), rcon, pending);
        await admin.Gameplay.SetAsync("pvp", "false", "1.21.9", false);
        await Assert.ThrowsAsync<BackendException>(() => admin.ApplyPendingAsync("1.21.9"));
        Assert.Equal(["pvp"], (await admin.Gameplay.ReadAsync("1.21.9", false)).Pending);
    }

    [Fact]
    public async Task ReadMixesPropsRulesAndUnavailable()
    {
        var rcon = new FakeBackend { OnRcon = () => "Gamerule x is currently set to: 0" };
        var admin = new ServerAdmin(new FakeSshRunner("allow-flight=true\nenv.VERSION=1.21.11\n"), rcon);
        var (values, pending) = await admin.Gameplay.ReadAsync("1.21.11", true);
        Assert.Equal("true", values["allow-flight"]);
        Assert.Equal("false", values["fire-tick"]);
        Assert.Equal("0", values["players-sleeping-percentage"]);
        Assert.Empty(pending);

        // offline: saved values only, old version lacks the radius
        var admin2 = new ServerAdmin(new FakeSshRunner("pvp=false\n"), rcon);
        await admin2.Gameplay.SetAsync("keep-inventory", "true", "1.20.4", false);
        var (off, pend) = await admin2.Gameplay.ReadAsync("1.20.4", false);
        Assert.Equal("false", off["pvp"]);
        Assert.Equal("true", off["keep-inventory"]);
        Assert.Equal("unavailable", off["fire-spread-radius"]);
        Assert.Equal(["keep-inventory"], pend);
        Assert.DoesNotContain("mob-griefing", off.Keys);
    }

    [Fact]
    public async Task RulesAreSavedPerWorldAndOnlyRunningOneApplies()
    {
        var pending = new PendingGameplay(null);
        var ssh = new GameplayWorldRunner { World = "Gronkh" };
        var rcon = new FakeBackend { OnRcon = () => "now set to" };
        var admin = new ServerAdmin(ssh, rcon, pending);
        await admin.Gameplay.SetAsync("pvp", "false", "1.21.9", false);
        Assert.Contains("for Notch", await admin.Gameplay.SetAsync("pvp", "true", "1.21.9", true, "Notch"), StringComparison.Ordinal);
        Assert.Empty(rcon.RconCommands);

        await admin.ApplyPendingAsync("1.21.9");
        Assert.Equal(["gamerule pvp false"], Set(rcon));
        Assert.Equal(["pvp"], (await admin.Gameplay.ReadAsync("1.21.9", false, "Notch")).Pending);

        // world switch: now Notch's value is set
        ssh.World = "Notch";
        await admin.ApplyPendingAsync("1.21.9");
        Assert.Equal(["gamerule pvp false", "gamerule pvp true"], Set(rcon));
        Assert.Empty((await admin.Gameplay.ReadAsync("1.21.9", false, "Notch")).Pending);
    }

    [Fact]
    public async Task ReadShowsSavedValuesOfAnotherWorld()
    {
        var admin = new ServerAdmin(new GameplayWorldRunner { World = "Gronkh" }, new FakeBackend { OnRcon = () => "set to: true" }, new PendingGameplay(null));
        await admin.Gameplay.SetAsync("keep-inventory", "false", "1.21.4", true, "Notch");
        var (other, pend) = await admin.Gameplay.ReadAsync("1.21.4", true, "Notch");
        Assert.Equal("false", other["keep-inventory"]);
        Assert.Equal(["keep-inventory"], pend);
        Assert.Equal("true", (await admin.Gameplay.ReadAsync("1.21.4", true)).Values["keep-inventory"]);
    }

    [Fact]
    public async Task WorldDeleteDropsItsSavedValues()
    {
        var pending = new PendingGameplay(null);
        var admin = new ServerAdmin(new GameplayWorldRunner { World = "Gronkh" }, new FakeBackend(), pending);
        await admin.Gameplay.SetAsync("pvp", "false", "1.21.9", false, "Notch");
        await admin.Gameplay.SetAsync("pvp", "false", "1.21.9", false, "Notch2");
        pending.Set("datapack:Notch/a.zip", "enable");
        await admin.ChangeAsync("world-delete", ["Notch"]);
        Assert.Equal(["own:Notch2/pvp"], pending.All.Keys.Where(k => !k.StartsWith("known:", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task OldFormatGoesToSelectedWorld()
    {
        var file = Path.Combine(Directory.CreateTempSubdirectory("mcwod-gp").FullName, "gameplay.json");
        File.WriteAllText(file, """{"pvp":"false","rule:Notch/keep-inventory":"true","datapack:Notch/a.zip":"enable"}""");
        var rcon = new FakeBackend { OnRcon = () => "now set to" };
        await new ServerAdmin(new GameplayWorldRunner { World = "Gronkh" }, rcon, new PendingGameplay(file)).ApplyPendingAsync("1.21.9");
        Assert.Equal(["gamerule pvp false"], Set(rcon));
        Assert.Equal(["datapack:Notch/a.zip", "own:Gronkh/pvp", "own:Notch/keep-inventory", "seen:Gronkh/pvp"], new PendingGameplay(file).All.Keys.Where(k => !k.StartsWith("known:", StringComparison.Ordinal)).Order());
        Directory.Delete(Path.GetDirectoryName(file)!, true);
    }

    [Fact]
    public void UnknownNewerVersionHasEveryKey()
    {
        var future = new Version(99, 9, 9);
        Assert.Equal(future, GameVersions.ParseVersion("99.9.9"));
        foreach (var key in Gameplay.WorldKeys)
        {
            var saved = Gameplay.SavedKey(key, future);
            Assert.NotNull(saved);
            Assert.NotNull(Gameplay.Resolve(key, future));
        }
    }

    // without the queries
    private static IEnumerable<string> Set(FakeBackend rcon) => rcon.RconCommands.Where(c => c.Split(' ').Length == 3);
}
