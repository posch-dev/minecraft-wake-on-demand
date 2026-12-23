using McWod.Core;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

// what a world has of its own, the game's default for the rest
public class WorldSettingsTests
{
    private const string V = "1.21.9";

    [Fact]
    public async Task ReadTakesHandEditsAsOwnValuesAndChangesNothing()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["difficulty"] = "hard", ["max-players"] = "20" } };

        var (current, worlds, defaults, own) = await server.Admin().Gameplay.WorldsAsync(V);

        Assert.Equal("Gronkh", current);
        Assert.Equal(["Gronkh", "Notch"], worlds);
        Assert.Equal(("easy", string.Empty), (defaults["difficulty"], defaults["resource-pack"]));
        Assert.Equal("hard", own["Gronkh"]["difficulty"]);
        Assert.DoesNotContain("max-players", own["Gronkh"].Keys);
        Assert.Equal("hard", own["Notch"]["difficulty"]);
        Assert.Empty(server.Changes);
    }

    [Fact]
    public async Task OwnValueOfThePlayedWorldGoesToTheServerTheOthersAreOnlySaved()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20" } };
        var admin = server.Admin();

        await admin.Gameplay.SetAsync("max-players", "5", V, false, "Gronkh");
        Assert.Contains("for Notch", await admin.Gameplay.SetAsync("max-players", "50", V, false, "Notch"), StringComparison.Ordinal);

        Assert.Equal(["props-set max-players 5"], server.Changes);
        Assert.Contains("props-check max-players=50", server.Sent);
        var (_, _, defaults, own) = await admin.Gameplay.WorldsAsync(V);
        Assert.Equal("20", defaults["max-players"]);
        Assert.Equal("5", own["Gronkh"]["max-players"]);
        Assert.Equal("50", own["Notch"]["max-players"]);
    }

    [Fact]
    public async Task ResetGoesBackToTheDefault()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20" } };
        var admin = server.Admin();
        await admin.Gameplay.SetAsync("max-players", "5", V, false, "Gronkh");
        Assert.Equal("5", server.Props["max-players"]);

        await admin.Gameplay.ResetAsync("max-players", "Gronkh", V, false);

        Assert.Equal("20", server.Props["max-players"]);
        Assert.DoesNotContain("max-players", (await admin.Gameplay.WorldsAsync(V)).Own["Gronkh"].Keys);
    }

    [Fact]
    public async Task OldMasterValuesBecomeOwnValuesOfEveryWorld()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "30", ["difficulty"] = "hard" } };
        var saved = new PendingGameplay(null);
        saved.Set(("master:max-players", "30"), ("master:difficulty", "hard"), ("own:Notch/max-players", "5"));

        var own = (await server.Admin(saved).Gameplay.WorldsAsync(V)).Own;

        Assert.Equal(("30", "hard"), (own["Gronkh"]["max-players"], own["Gronkh"]["difficulty"]));
        Assert.Equal(("5", "hard"), (own["Notch"]["max-players"], own["Notch"]["difficulty"]));
        Assert.DoesNotContain(saved.All.Keys, k => k.StartsWith("master:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task HandEditBelongsToThePlayedWorld()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20" } };
        var admin = server.Admin();
        await admin.Gameplay.WorldsAsync(V);

        server.Props["max-players"] = "7";
        var own = (await admin.Gameplay.WorldsAsync(V)).Own;

        Assert.Equal("7", own["Gronkh"]["max-players"]);
        Assert.Empty(server.Changes);

        // back by hand = the default again
        server.Props["max-players"] = "20";
        Assert.DoesNotContain("max-players", (await admin.Gameplay.WorldsAsync(V)).Own["Gronkh"].Keys);
    }

    [Fact]
    public async Task OneWorldKeepsItsPropertiesAsItsOwn()
    {
        var server = new WorldServerFake("Gronkh") { Props = { ["max-players"] = "20" } };
        var admin = server.Admin();
        await admin.Gameplay.SetAsync("max-players", "5", V, false, "Gronkh");
        server.Props["difficulty"] = "hard";

        var own = (await admin.Gameplay.WorldsAsync(V)).Own["Gronkh"];

        Assert.Equal(("5", "hard"), (own["max-players"], own["difficulty"]));
    }

    [Fact]
    public async Task RefusedChangeIsNotSaved()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20" } };
        var admin = server.Admin();
        await admin.Gameplay.WorldsAsync(V);
        server.Refuse = true;

        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetAsync("max-players", "5", V, false, "Gronkh"));
        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetAsync("max-players", "5000", V, false, "Notch"));

        Assert.All((await admin.Gameplay.WorldsAsync(V)).Own.Values, Assert.Empty);
    }

    [Theory]
    [InlineData("hardcore", "true", "Notch", "when a world is made")]
    [InlineData("online-mode", "true", "Notch", "unknown setting")]
    [InlineData("max-players", "5", "Dner", "no world Dner")]
    [InlineData("max-players", "5", "*", "bad world name")]
    public async Task ChangesThatCanNotBe(string key, string value, string world, string why)
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20" } };

        var e = await Assert.ThrowsAsync<BackendException>(() => server.Admin().Gameplay.SetAsync(key, value, V, false, world));

        Assert.Contains(why, e.Message, StringComparison.Ordinal);
        Assert.Empty(server.Changes);
    }

    [Fact]
    public async Task RulesThatWereThereStayWithTheirWorld()
    {
        var server = new WorldServerFake("Gronkh", "Notch");
        server.Rules("Gronkh")["keepInventory"] = "true";
        server.Rules("Notch")["mobGriefing"] = "false";
        var admin = server.Admin();
        await admin.ApplyPendingAsync(V);
        Assert.Empty(server.RulesSet);

        // set while Notch was never seen running
        await admin.Gameplay.SetAsync("pvp", "false", V, true, "Notch");
        server.Props["level-name"] = "Notch";
        await admin.ApplyPendingAsync(V);

        Assert.Equal(("false", "false"), (server.Rules("Notch")["mobGriefing"], server.Rules("Notch")["pvp"]));
        var own = (await admin.Gameplay.WorldsAsync(V)).Own;
        Assert.Equal(["keep-inventory"], own["Gronkh"].Keys);
        Assert.Equal(["mob-griefing", "pvp"], own["Notch"].Keys.Order());
    }

    [Fact]
    public async Task RuleSetInTheGameIsKeptOneSetHereIsPushed()
    {
        var server = new WorldServerFake("Gronkh", "Notch");
        var admin = server.Admin();
        await admin.ApplyPendingAsync(V);

        server.Rules("Gronkh")["keepInventory"] = "true";
        await admin.Gameplay.SetAsync("pvp", "false", V, false, "Gronkh");
        await admin.ApplyPendingAsync(V);

        Assert.Equal(["gamerule pvp false"], server.RulesSet);
        Assert.Equal("true", (await admin.Gameplay.WorldsAsync(V)).Own["Gronkh"]["keep-inventory"]);

        await admin.Gameplay.ResetAsync("keep-inventory", "Gronkh", V, true);
        Assert.Equal("false", server.Rules("Gronkh")["keepInventory"]);
    }

    [Fact]
    public async Task FireOffAndRadiusAreOneValueOnNewServers()
    {
        var server = new WorldServerFake("Gronkh", "Notch");
        var admin = server.Admin();

        await admin.Gameplay.SetAsync("fire-tick", "false", "1.21.11", false, "Notch");
        var (_, _, defaults, own) = await admin.Gameplay.WorldsAsync("1.21.11");

        Assert.Equal(("true", "128"), (defaults["fire-tick"], defaults["fire-spread-radius"]));
        Assert.Equal(("false", "0"), (own["Notch"]["fire-tick"], own["Notch"]["fire-spread-radius"]));
    }

    [Fact]
    public async Task PackLinkSavesItsSumAndDroppingItDropsTheSum()
    {
        var server = new WorldServerFake("Gronkh") { Props = { ["max-players"] = "20" } };
        var admin = server.Admin();
        admin.Gameplay.PackSha1 = (_, _) => Task.FromResult("0123456789abcdef0123456789abcdef01234567");

        await admin.Gameplay.SetAsync("resource-pack", "https://example.org/p.zip", V, false);
        Assert.Equal(["props-set resource-pack https://example.org/p.zip", "props-set resource-pack-sha1 0123456789abcdef0123456789abcdef01234567"], server.Changes);

        await admin.Gameplay.SetAsync("resource-pack", string.Empty, V, false);
        Assert.Equal(string.Empty, server.Props["resource-pack-sha1"]);
    }

    [Fact]
    public async Task PackThatCannotBeLoadedChangesNothing()
    {
        var server = new WorldServerFake("Gronkh") { Props = { ["max-players"] = "20" } };
        var admin = server.Admin();
        admin.Gameplay.PackSha1 = (_, _) => throw new BackendException("the pack link answers 404");

        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetAsync("resource-pack", "https://example.org/p.zip", V, false));
        Assert.Empty(server.Changes);
    }

    [Fact]
    public async Task EscapedLinkInTheFileIsNoHandEdit()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20", ["resource-pack"] = "https://example.org/p.zip?a=1" } };
        var admin = server.Admin();
        await admin.Gameplay.WorldsAsync(V);

        // minecraft wrote the file again
        server.Props["resource-pack"] = @"https\://example.org/p.zip?a\=1";

        Assert.Equal("https://example.org/p.zip?a=1", (await admin.Gameplay.WorldsAsync(V)).Own["Gronkh"]["resource-pack"]);
    }

    [Fact]
    public async Task SwitchTakesAllValuesOfTheWorldInOneCommand()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20", ["difficulty"] = "easy", ["online-mode"] = "true" } };
        var admin = server.Admin();
        await admin.Gameplay.SetAsync("max-players", "50", V, false, "Notch");

        // by hand, right before the switch
        server.Props["difficulty"] = "hard";
        await admin.Gameplay.SelectAsync(["Notch"], V);

        var sent = Assert.Single(server.Changes);
        Assert.StartsWith("world-select Notch ", sent, StringComparison.Ordinal);
        Assert.Contains(" resource-pack=", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("online-mode", sent, StringComparison.Ordinal);
        Assert.Equal(("50", "easy"), (server.Props["max-players"], server.Props["difficulty"]));

        await admin.Gameplay.SelectAsync(["Gronkh"], V);
        Assert.Equal(("20", "hard"), (server.Props["max-players"], server.Props["difficulty"]));
    }

    [Fact]
    public async Task SwitchPicksTheSettingsOfTheTargetVersion()
    {
        var server = new WorldServerFake("Gronkh", "Notch");
        var admin = server.Admin();
        await admin.Gameplay.SetBuildAsync("Notch", "version", "1.19.4", V);

        await admin.Gameplay.SelectAsync(["Notch"], V);
        Assert.DoesNotContain("accepts-transfers", server.Changes.Last(), StringComparison.Ordinal);
        Assert.Contains("spawn-animals=", server.Changes.Last(), StringComparison.Ordinal);

        // the old world ran, the next one is 1.21.9 again
        await admin.Gameplay.SelectAsync(["Gronkh"], "1.19.4");
        Assert.Contains("accepts-transfers=false", server.Changes.Last(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RenamedWorldKeepsItsSettings()
    {
        var server = new WorldServerFake("Gronkh", "Notch");
        var admin = server.Admin();
        await admin.Gameplay.SetAsync("accepts-transfers", "true", V, false);

        await admin.Gameplay.RenameAsync("Gronkh", "Dner", V);

        Assert.True(admin.Gameplay.Transfers("Dner", V));
        Assert.False(admin.Gameplay.Transfers("Gronkh", V));
        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.RenameAsync("Gronkh", "Zombey", V));
        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.RenameAsync("Dner", "a b", V));
    }

    [Fact]
    public async Task TransferIsPerWorldNeedsTheVersionAndAHost()
    {
        var server = new WorldServerFake("Gronkh", "Notch");
        var admin = server.Admin();
        admin.Gameplay.TransferReady = () => false;
        var ex = await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetAsync("accepts-transfers", "true", V, false));
        Assert.Contains("McWOD", ex.Message, StringComparison.Ordinal);

        admin.Gameplay.TransferReady = () => true;
        await admin.Gameplay.SetAsync("accepts-transfers", "true", V, false);
        Assert.True(admin.Gameplay.Transfers("Gronkh", V));
        Assert.False(admin.Gameplay.Transfers("Notch", V));
        Assert.False(admin.Gameplay.Transfers("Gronkh", "1.19.4"));
        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetAsync("accepts-transfers", "true", "1.19.4", false));
    }

    [Fact]
    public async Task OldConfigSwitchIsTakenByEveryWorldOnce()
    {
        // the old switch had set the property of the running world
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["accepts-transfers"] = "true" } };
        var saved = new PendingGameplay(null);
        saved.Set(Gameplay.TransferLegacy, "true");
        var admin = server.Admin(saved);

        var (_, _, _, own) = await admin.Gameplay.WorldsAsync(V);

        Assert.Equal(("true", "true"), (own["Gronkh"]["accepts-transfers"], own["Notch"]["accepts-transfers"]));
        Assert.DoesNotContain(Gameplay.TransferLegacy, saved.All.Keys);
    }

    [Fact]
    public async Task RefusedSwitchLeavesEverything()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20" } };
        var admin = server.Admin();
        await admin.Gameplay.SetAsync("max-players", "50", V, false, "Notch");
        server.Refuse = true;

        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SelectAsync(["Notch"], V));

        var (current, _, _, own) = await admin.Gameplay.WorldsAsync(V);
        Assert.Equal(("Gronkh", "20"), (current, server.Props["max-players"]));
        Assert.Empty(own["Gronkh"]);
    }

    [Fact]
    public async Task NewWorldStartsWithTheDefaultsAndItsOwnHardcore()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20", ["hardcore"] = "false" } };
        var admin = server.Admin();
        await admin.Gameplay.SetAsync("max-players", "5", V, false, "Gronkh");

        await admin.Gameplay.CreateAsync(["Dner", "42", "hardcore=true"], V);
        Assert.StartsWith("world-create Dner 42 ", server.Changes.Last(), StringComparison.Ordinal);
        Assert.Equal(("20", "true"), (server.Props["max-players"], server.Props["hardcore"]));
        Assert.Equal(["hardcore"], (await admin.Gameplay.WorldsAsync(V)).Own["Dner"].Keys);

        // the next one is not hardcore by accident
        await admin.Gameplay.CreateAsync(["Zombey"], V);
        Assert.Equal("false", server.Props["hardcore"]);
    }

    [Fact]
    public async Task NewWorldTakesAllValuesAndThePlayedOneKeepsItsOwn()
    {
        var server = new WorldServerFake("Gronkh") { Props = { ["max-players"] = "20", ["env.VERSION"] = "1.21.4", ["env.TYPE"] = "PAPER" } };
        var admin = server.Admin();
        admin.Gameplay.TransferReady = () => true;
        await admin.Gameplay.SetAsync("max-players", "5", V, false, "Gronkh");

        await admin.Gameplay.CreateAsync(["Dner", "42", "max-players=8", "pvp=false", "accepts-transfers=true", "mc-version=1.21.9", "mc-type=FABRIC"], V);

        var (_, _, _, own) = await admin.Gameplay.WorldsAsync(V);
        Assert.Equal(("8", "FABRIC", "1.21.9"), (server.Props["max-players"], server.Props["env.TYPE"], server.Props["env.VERSION"]));
        Assert.Equal(("8", "false", "true"), (own["Dner"]["max-players"], own["Dner"]["pvp"], own["Dner"]["accepts-transfers"]));
        Assert.Equal("5", own["Gronkh"]["max-players"]);
        Assert.Equal(["1.21.9", "FABRIC"], [(await admin.Gameplay.BuildsAsync(V))["Dner"].Version, (await admin.Gameplay.BuildsAsync(V))["Dner"].Type]);
    }

    [Theory]
    [InlineData("max-players=lots", "max-players")]
    [InlineData("difficulty=insane", "difficulty")]
    [InlineData("pvp=2", "pvp")]
    [InlineData("mc-version=bad!", "version")]
    [InlineData("accepts-transfers=true", "accepts-transfers")]
    public async Task BadNewWorldValueNamesItsFieldAndKeepsNothing(string word, string field)
    {
        var server = new WorldServerFake("Gronkh") { Props = { ["env.VERSION"] = "1.21.4" } };
        var saved = new PendingGameplay(null);
        var admin = server.Admin(saved);
        admin.Gameplay.TransferReady = () => false;

        var e = await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.CreateAsync(["Dner", word], V));

        Assert.StartsWith(field + ": ", e.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(saved.All.Keys, k => k.Contains("Dner", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OldVersionRefusesAConnectionButTakesTheRest()
    {
        var server = new WorldServerFake("Gronkh") { Props = { ["env.VERSION"] = "1.21.9" } };
        var admin = server.Admin();

        var e = await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.CreateAsync(["Dner", "accepts-transfers=false", "mc-version=1.19.4"], V));
        await admin.Gameplay.CreateAsync(["Dner", "max-players=3", "mc-version=1.19.4"], V);

        Assert.Equal("accepts-transfers: not available in 1.19.4", e.Message);
        Assert.Equal("3", server.Props["max-players"]);
    }

    [Fact]
    public async Task DeletedWorldLeavesNothingForTheNextOfItsName()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20" } };
        var saved = new PendingGameplay(null);
        var admin = server.Admin(saved);
        await admin.Gameplay.SetAsync("max-players", "50", V, false, "Notch");
        await admin.Gameplay.SetAsync("pvp", "false", V, false, "Notch");

        await admin.ChangeAsync("world-delete", ["Notch"]);

        Assert.DoesNotContain(saved.All.Keys, k => k.Contains("Notch", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Dner", "bogus=5")]
    [InlineData("Dner", "max-players=5", "max-players=6")]
    [InlineData("Dner", "1", "2")]
    [InlineData("Dner", "hardcore=true", "1")]
    public async Task NewWorldTakesNoOtherSettings(params string[] args) =>
        await Assert.ThrowsAsync<BackendException>(() => new WorldServerFake("Gronkh").Admin().Gameplay.CreateAsync(args, V));

    [Fact]
    public async Task MovedSwitchesFromThePropertiesBecomeRulesAfterAnUpgrade()
    {
        var server = new WorldServerFake("Gronkh") { Props = { ["env.VERSION"] = "1.21.8", ["pvp"] = "false", ["spawn-monsters"] = "false", ["allow-nether"] = "false", ["enable-command-block"] = "false" } };
        var admin = server.Admin();
        await admin.Gameplay.ReadAsync("1.21.8", false);

        foreach (var key in new[] { "pvp", "spawn-monsters", "allow-nether", "enable-command-block" })
        {
            server.Props.Remove(key);
        }

        server.Props["env.VERSION"] = "26.1.2";
        await admin.ApplyPendingAsync("26.1.2");

        Assert.Equal(["gamerule allow_entering_nether_using_portals false", "gamerule command_blocks_work false", "gamerule pvp false", "gamerule spawn_monsters false"], server.RulesSet.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void BrokenFileIsKeptBesideTheNewOne()
    {
        var dir = Directory.CreateTempSubdirectory("mcwod-gp").FullName;
        var file = Path.Combine(dir, "gameplay.json");
        File.WriteAllText(file, "{\"own:Notch/pvp\":");

        new PendingGameplay(file).Set("a", "b");

        Assert.Equal("{\"own:Notch/pvp\":", File.ReadAllText(file + ".broken"));
        Assert.Equal("b", new PendingGameplay(file).All["a"]);
        Directory.Delete(dir, true);
    }

    [Fact]
    public async Task ChangeThatCanNotBeWrittenDownSaysSo()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["max-players"] = "20" } };
        var admin = server.Admin(new PendingGameplay("/nonexistent-mcwod/gameplay.json"));

        var e = await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetAsync("max-players", "5", V, false, "Notch"));

        Assert.Contains("could not be saved", e.Message, StringComparison.Ordinal);
    }
}
