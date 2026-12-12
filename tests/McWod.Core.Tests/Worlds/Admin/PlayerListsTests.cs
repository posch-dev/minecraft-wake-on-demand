using McWod.Core;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

// whitelist, ops and bans: one of each for the whole server
public class PlayerListsTests
{
    private const string V = "1.21.9";

    private readonly WorldServerFake _server = new("Gronkh", "Notch") { Props = { ["white-list"] = "true", ["op-permission-level"] = "3" } };

    public PlayerListsTests()
    {
        _server.InGame("whitelist", true, "Paluten");
        _server.InGame("whitelist", true, "Zombey");
        _server.InGame("bans", true, "Dner", "Griefing - don't!");
    }

    [Fact]
    public async Task FirstReadTakesTheFilesAndChangesNothing()
    {
        var state = await _server.Admin().Lists.AllAsync(true);

        Assert.Equal(["Paluten", "Zombey"], state.Names["whitelist"]);
        Assert.Equal(["Dner"], state.Names["bans"]);
        Assert.Empty(state.Names["ops"]);
        Assert.Empty(_server.Changes);
    }

    [Fact]
    public async Task LiveChangeGoesToTheServerAndStays()
    {
        var lists = _server.Admin().Lists;

        await lists.ChangeAsync("ops", ["add", "Paluten"], true);
        await lists.ChangeAsync("whitelist", ["add", "Stegi"], true);

        Assert.Equal(["ops add Paluten", "whitelist add Stegi"], _server.Changes);
        var state = await lists.AllAsync(true);
        Assert.Equal(["Paluten", "Zombey", "Stegi"], state.Names["whitelist"]);
        Assert.Equal(["Paluten"], state.Names["ops"]);
        Assert.Empty(state.Waiting["bans"]);
    }

    [Fact]
    public async Task WaitingChangesAndReasonsComeWithTheLists()
    {
        var lists = _server.Admin().Lists;
        await lists.AllAsync(true);

        await lists.ChangeAsync("bans", ["add", "Stegi", "Griefing"], false);
        var state = await lists.AllAsync(false);

        Assert.Equal(["+Stegi"], state.Waiting["bans"]);
        Assert.Empty(state.Waiting["ops"]);
        Assert.Equal("Griefing", state.Reasons["Stegi"]);
        Assert.Equal("Griefing - don't!", state.Reasons["Dner"]);
    }

    [Fact]
    public async Task ChangeInTheGameIsTakenOver()
    {
        var lists = _server.Admin().Lists;
        await lists.AllAsync(true);
        _server.InGame("bans", true, "Stegi", "in the game");
        _server.InGame("whitelist", false, "Zombey");

        var state = await lists.AllAsync(true);

        Assert.Equal(["Dner", "Stegi"], state.Names["bans"]);
        Assert.Equal(["Paluten"], state.Names["whitelist"]);
        Assert.Equal("in the game", state.Reasons["Stegi"]);
    }

    [Fact]
    public async Task WorldSwitchLeavesTheListsAlone()
    {
        var admin = _server.Admin();
        await admin.Lists.ChangeAsync("bans", ["add", "Stegi"], true);
        var before = _server.Changes.Count();

        await admin.Gameplay.SelectAsync(["Notch"], V);
        await admin.Gameplay.CreateAsync(["Stegi", "42"], V);

        Assert.All(_server.Changes.Skip(before), c => Assert.DoesNotContain("lists", c, StringComparison.Ordinal));
        Assert.Equal(["Dner", "Stegi"], (await admin.Lists.AllAsync(true)).Names["bans"]);
        Assert.Equal(["Dner", "Stegi"], _server.Players("bans"));
    }

    [Fact]
    public async Task SleepingChangesAreInTheFilesBeforeTheStart()
    {
        var admin = _server.Admin();
        await admin.Lists.AllAsync(true);
        await admin.Lists.ChangeAsync("bans", ["add", "Zombey", "Griefing"], false);
        await admin.Lists.ChangeAsync("whitelist", ["remove", "Paluten"], false);
        Assert.True(admin.Lists.Unsafe);

        await admin.BeforeStartAsync();

        Assert.Equal(["Dner", "Zombey"], _server.Players("bans"));
        Assert.Equal(["Zombey"], _server.Players("whitelist"));
        var ban = ListFile.Parse(_server.Files["bans"])[1];
        Assert.Equal(("id-Zombey", "Griefing"), (ban.Uuid, ban.Reason));
        Assert.StartsWith("lists-set ", Assert.Single(_server.Changes), StringComparison.Ordinal);
        Assert.False(admin.Lists.Unsafe);

        // nothing left to do
        await admin.BeforeStartAsync();
        Assert.Single(_server.Changes);
    }

    [Theory]
    [InlineData("PAPER", "false", "on", true)]
    [InlineData("PAPER", "true", "off", false)]
    [InlineData("FABRIC", "false", "off", false)]
    public async Task StartSwitchesProxyProtocolByTypeAndMode(string type, string transfer, string sent, bool on)
    {
        _server.Props["env.TYPE"] = type;
        var admin = _server.Admin();
        await admin.Gameplay.SetAsync(Gameplay.AcceptsTransfers, transfer, V, false, "Gronkh");

        await admin.BeforeStartAsync();

        Assert.Equal(on, admin.ProxyProtocol);
        Assert.Contains("proxy-protocol " + sent, _server.Sent);
    }

    [Theory]
    [InlineData("1.18.2", false)]
    [InlineData("1.8.8", false)]
    [InlineData("1.19", true)]
    [InlineData("LATEST", true)]
    public async Task OldPaperGetsNoProxyHeader(string version, bool on)
    {
        _server.Props["env.TYPE"] = "PAPER";
        _server.Props["env.VERSION"] = version;
        var admin = _server.Admin();

        await admin.BeforeStartAsync();

        Assert.Equal(on, admin.ProxyProtocol);
        Assert.Contains("proxy-protocol " + (on ? "on" : "off"), _server.Sent);
    }

    [Fact]
    public async Task OldWrapperStartsWithoutTheHeaderAndWarns()
    {
        _server.Props["env.TYPE"] = "PAPER";
        _server.NoProxyVerb = true;
        var admin = _server.Admin();
        var warned = new List<string>();
        admin.Warn = warned.Add;

        await admin.BeforeStartAsync();

        Assert.False(admin.ProxyProtocol);
        Assert.Contains("proxy-protocol", Assert.Single(warned), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProxyProtocolFlagSurvivesAMcwodRestart()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        try
        {
            await _server.Admin(new PendingGameplay(path)).BeforeStartAsync();

            Assert.True(_server.Admin(new PendingGameplay(path)).ProxyProtocol);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task NameOnlyTheServerKnowsIsSetAfterTheStart()
    {
        var admin = _server.Admin();
        await admin.Lists.AllAsync(true);
        await admin.Lists.ChangeAsync("bans", ["add", "Stegi", "Griefing"], false);

        await admin.BeforeStartAsync();
        Assert.Equal(["Dner"], _server.Players("bans"));
        Assert.True(admin.Lists.Unsafe);

        await admin.ApplyPendingAsync(V);
        Assert.Contains("bans add Stegi Griefing", _server.Changes);
        Assert.False(admin.Lists.Unsafe);
    }

    [Fact]
    public async Task WhitelistTurnedOnAsleepIsOnBeforeTheStart()
    {
        _server.Props["white-list"] = "false";
        var admin = _server.Admin();
        await admin.Lists.WhitelistOnAsync(true);
        await admin.Lists.ChangeAsync("whitelist", ["on"], false);
        Assert.True(admin.Lists.Unsafe);

        await admin.BeforeStartAsync();

        Assert.Equal("true", _server.Props["white-list"]);
        Assert.False(admin.Lists.Unsafe);
    }

    [Fact]
    public async Task WhitelistSwitchIsNotAWorldValue()
    {
        _server.Props["white-list"] = "false";
        var admin = _server.Admin();
        await admin.Lists.WhitelistOnAsync(true);
        await admin.Lists.ChangeAsync("whitelist", ["on"], false);

        await admin.Gameplay.SelectAsync(["Notch"], V);

        Assert.DoesNotContain(_server.Changes, c => c.Contains("white-list", StringComparison.Ordinal));
        Assert.Equal("false", _server.Props["white-list"]);
        Assert.True(await admin.Lists.WhitelistOnAsync(false));
    }

    [Fact]
    public async Task FailedWriteSaysSoAndTriesAgainNextTime()
    {
        var admin = _server.Admin();
        await admin.Lists.AllAsync(true);
        await admin.Lists.ChangeAsync("bans", ["add", "Zombey"], false);
        _server.Refuse = true;
        await Assert.ThrowsAsync<BackendException>(() => admin.BeforeStartAsync());
        Assert.True(admin.Lists.Unsafe);

        _server.Refuse = false;
        await admin.BeforeStartAsync();
        Assert.Contains("Zombey", _server.Players("bans"));
    }

    [Fact]
    public async Task CopyFromBeforeBecomesTheList()
    {
        var saved = new PendingGameplay(null);
        saved.Set(("known:whitelist", "Paluten,Zombey"), ("known:ops", "Notch"), ("known:bans", "Dner"), ("list:whitelist/Stegi", "add"), ("list:whitelist/Zombey", "remove"));

        var all = await _server.Admin(saved).Lists.AllAsync(false);
        var (names, pending) = (all.Names["whitelist"], all.Waiting["whitelist"]);

        Assert.Equal(["Paluten", "Stegi"], names);
        Assert.Equal(["+Stegi", "-Zombey"], pending);
        Assert.Empty(_server.Sent);
        Assert.DoesNotContain(saved.All.Keys, k => k.StartsWith("list:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OldPerWorldListsAreIgnored()
    {
        var saved = new PendingGameplay(null);
        saved.Set(("master:bans", "Rotpilz"), ("own:Notch/bans", "+Zombey"));

        Assert.Equal(["Dner"], (await _server.Admin(saved).Lists.AllAsync(true)).Names["bans"]);
    }

    [Theory]
    [InlineData("bans", "add", "Dner", "world=Notch")]
    [InlineData("bans", "reset", "Dner")]
    [InlineData("ops", "on")]
    [InlineData("kicks", "add", "Dner")]
    public async Task BadChangesAreRefused(string list, params string[] args)
    {
        await Assert.ThrowsAsync<BackendException>(() => _server.Admin().Lists.ChangeAsync(list, args, true));
        Assert.Empty(_server.Changes);
    }
}
