using McWod.App.Control;
using McWod.App.Settings;

namespace McWod.Core.Tests.App.Settings;

// the Server form with worlds that differ
public class ServerFormWorldsTests
{
    private static readonly Dictionary<string, string> Props = new()
    {
        ["env.VERSION"] = "1.21.9",
        ["env.TYPE"] = "PAPER",
        ["env.MEMORY"] = "6G",
        ["level-name"] = "Gronkh",
        ["max-players"] = "5",
        ["difficulty"] = "easy",
        ["online-mode"] = "true",
    };

    [Fact]
    public void ShowsTheSelectedWorldWithWhatIsItsOwn()
    {
        var f = Make();

        Assert.Equal("Gronkh", f.Target);
        Assert.Equal(("5", true, "20"), (Field(f, "max-players").Value, Field(f, "max-players").Own, Field(f, "max-players").Master));
        Assert.Equal(("easy", false, "easy"), (Field(f, "difficulty").Value, Field(f, "difficulty").Own, Field(f, "difficulty").Master));
        Assert.Equal((false, null), (Field(f, "online-mode").PerWorld, Field(f, "online-mode").Master));
        Assert.False(Field(f, "ram").PerWorld);

        // only picked when a world is made
        Assert.DoesNotContain(f.Fields, x => x.Id == "hardcore");
    }

    [Fact]
    public void AnotherWorldIsEditedWithoutARestart()
    {
        var f = Make("Notch");
        Assert.Equal(("20", "hard", "false"), (Field(f, "max-players").Value, Field(f, "difficulty").Value, Field(f, "gameplay:pvp").Value));
        Assert.Equal("Gameplay (world Notch)", f.Groups[^1].Title);

        f.Apply(new Dictionary<string, string> { ["max-players"] = "50", ["gameplay:pvp"] = "true" });

        Assert.Equal([["gameplay-set", "max-players", "50", "Notch"], ["gameplay-set", "pvp", "true", "Notch"]], f.Pending().Select(p => p.Words));
        Assert.False(f.Check().Restart);

        // the whole server still restarts
        f.Apply(new Dictionary<string, string> { ["ram"] = "8" });
        Assert.True(f.Check().Restart);
    }

    [Fact]
    public void ResetGoesBackToTheDefault()
    {
        var f = Make();

        f.Reset(["max-players", "difficulty", "ram"]);

        Assert.Equal(["gameplay-reset", "max-players", "Gronkh"], Assert.Single(f.Pending()).Words);
        Assert.Equal(["Slots: 5 -> 20"], f.Check().Changes);
        var line = Assert.Single(f.History(DateTimeOffset.UnixEpoch, "web"));
        Assert.Equal(("Gronkh", "5", "20"), (line.World, line.Old, line.New));
    }

    [Fact]
    public void ResetOfAnOwnValueThatEqualsTheDefaultIsStillSaved()
    {
        var worlds = Worlds("Gronkh", "Notch");
        worlds.Own["Gronkh"]["max-players"] = "20";
        var f = new ServerForm(Props, null, null, null, worlds);

        f.Reset(["max-players"]);

        Assert.Equal(["Slots: back to the default"], f.Check().Changes);
        Assert.Single(f.Pending());
    }

    [Theory]
    [InlineData("Gronkh", "Notch")]
    [InlineData("Gronkh")]
    public void GameFlagDoesNotDependOnTheNumberOfWorlds(params string[] names)
    {
        var f = Make(null, names);

        Assert.True(Field(f, "gameplay:pvp").Game);
        Assert.True(Field(f, "max-players").Game);
        Assert.False(Field(f, "ram").Game);
        Assert.All(f.Palette("server").Where(e => e.Id is "gameplay:pvp" or "max-players"), e => Assert.True(e.Game));
    }

    [Fact]
    public void OneWorldLooksLikeNoWorlds()
    {
        var f = Make(null, "Gronkh");
        f.Apply(new Dictionary<string, string> { ["max-players"] = "50" });

        Assert.Null(f.Target);
        Assert.Equal((true, false, null), (Field(f, "max-players").PerWorld, Field(f, "max-players").Own, Field(f, "max-players").Master));
        Assert.Equal(["props-set", "max-players", "50"], Assert.Single(f.Pending()).Words);
        Assert.Null(Assert.Single(f.History(DateTimeOffset.UnixEpoch, "web")).World);
        Assert.All(f.Palette("server"), e => Assert.Null(e.World));
    }

    [Fact]
    public void HistoryAndPaletteKnowTheWorldOnlyWhereItCounts()
    {
        var f = Make("Notch");
        f.Apply(new Dictionary<string, string> { ["max-players"] = "30", ["ram"] = "8" });

        Assert.Equal([("max-players", "Notch"), ("ram", null)], f.History(DateTimeOffset.UnixEpoch, "cli").Select(c => (c.Id, c.World)).OrderBy(c => c.Id));
        Assert.Equal("Gronkh", Make().Palette("server").Single(e => e.Id == "max-players").World);
        Assert.Null(Make().Palette("server").Single(e => e.Id == "ram").World);
    }

    [Fact]
    public void VersionAndTypeAreTheWorldsOwnAndSavedWithoutTheServerRunningThem()
    {
        var worlds = Worlds("Gronkh", "Notch");
        worlds.Builds = new() { ["Gronkh"] = new() { ["version"] = "1.21.9", ["type"] = "PAPER" }, ["Notch"] = new() { ["version"] = "1.20.1", ["type"] = "FABRIC" } };
        var f = new ServerForm(Props, new StatusReply { State = "online", Version = "1.21.9" }, new Dictionary<string, string>(), null, worlds, "Notch");

        Assert.Equal(("1.20.1", "Fabric", true, true), (Field(f, "version").Value, Field(f, "type").Value, Field(f, "version").Game, Field(f, "type").Game));

        // no transfer before 1.20.5
        Assert.DoesNotContain(f.Shown, x => x.Id == "accepts-transfers");
        f.Apply(new Dictionary<string, string> { ["version"] = "1.21.4" });
        Assert.Equal(["world-build", "Notch", "version", "1.21.4"], f.Pending().Single().Words);
        Assert.False(Field(f, "version").Restart);
    }

    private static WorldSettingsReply Worlds(params string[] names) => new()
    {
        Ok = true,
        Current = names[0],
        Worlds = names,
        Defaults = new() { ["max-players"] = "20", ["difficulty"] = "easy", ["pvp"] = "true" },
        Own = new() { ["Gronkh"] = new() { ["max-players"] = "5" }, ["Notch"] = new() { ["difficulty"] = "hard", ["pvp"] = "false" } },
    };

    private static ServerForm Make(string? target = null, params string[] names) =>
        new(Props, new StatusReply { State = "online", Version = "1.21.9" }, new Dictionary<string, string> { ["pvp"] = "true" }, null, Worlds(names.Length > 0 ? names : ["Gronkh", "Notch"]), target);

    private static FormField Field(ServerForm f, string id) => f.Fields.Single(x => x.Id == id);
}
