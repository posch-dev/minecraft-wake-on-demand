using McWod.App.Control;
using McWod.App.Settings;

namespace McWod.Core.Tests.App.Settings;

public class ServerFormTests
{
    private static readonly Dictionary<string, string> Props = new()
    {
        ["env.VERSION"] = "1.21.4",
        ["env.TYPE"] = "PAPER",
        ["env.MEMORY"] = "6G",
        ["level-name"] = "Notchland",
        ["white-list"] = "true",
        ["view-distance"] = "12",
        ["max-tick-time"] = "-1",
    };

    [Fact]
    public void ReadsValuesFromProps()
    {
        var f = Make();

        Assert.Equal("Paper", Field(f, "type").Value);
        Assert.Equal("1.21.4", Field(f, "version").Value);
        Assert.Equal("6", Field(f, "ram").Value);
        Assert.Equal("12", Field(f, "view-distance").Value);
        Assert.Equal("true", Field(f, "white-list").Value);
        Assert.Equal("true", Field(f, "gameplay:keep-inventory").Value);
        Assert.Equal("Gameplay (world Notchland)", f.Groups[^1].Title);
        Assert.Empty(f.Check().Changes);
    }

    [Fact]
    public void WorldKeysAreGameSettingsWithoutAnyWorlds()
    {
        var f = Make();

        Assert.All(["gameplay:keep-inventory", "max-players", "force-gamemode"], id => Assert.True(Field(f, id).Game));
        Assert.All(["ram", "enable-query", "online-mode"], id => Assert.False(Field(f, id).Game));
        Assert.True(f.Palette("server").Single(e => e.Id == "gameplay:keep-inventory").Game);
    }

    [Fact]
    public void DependentFieldPointsAtItsSwitch()
    {
        var f = Make();

        Assert.Null(Field(f, "enforce-whitelist").Lock);
        Assert.Equal("false", Field(f, "max-tick-time:on").Value);
        Assert.NotNull(Field(f, "max-tick-time").Lock);
        f.Apply(new Dictionary<string, string> { ["white-list"] = "false", ["max-tick-time:on"] = "true" });
        Assert.NotNull(Field(f, "enforce-whitelist").Lock);
        Assert.False(f.Check().Locks.ContainsKey("max-tick-time"));
    }

    [Fact]
    public void OldVersionLocksPropertiesButNotTheRam()
    {
        var f = Make(new Dictionary<string, string>(Props) { ["env.VERSION"] = "1.19.4" });

        Assert.Equal(Locks.FromProps, Field(f, "view-distance").Lock);
        Assert.Null(Field(f, "ram").Lock);
    }

    [Fact]
    public void ResourcePackFieldsAreSavedAsProperties()
    {
        var f = Make();
        f.Apply(new Dictionary<string, string> { ["resource-pack"] = "https://example.org/p.zip", ["require-resource-pack"] = "true", ["resource-pack-sha1"] = string.Empty });

        Assert.Equal("true", Field(f, "require-resource-pack").Value);
        Assert.Contains(f.Pending(), p => p.Words.SequenceEqual(["props-set", "resource-pack", "https://example.org/p.zip"]));
        Assert.Contains(f.Pending(), p => p.Words.SequenceEqual(["props-set", "require-resource-pack", "true"]));
    }

    [Fact]
    public void LockedFieldKeepsItsValue()
    {
        var f = Make(new Dictionary<string, string>(Props) { ["env.VERSION"] = "1.19.4" });
        f.Apply(new Dictionary<string, string> { ["view-distance"] = "20", ["ram"] = "8" });

        Assert.Equal(["RAM (GB): 6 -> 8"], f.Check().Changes);
    }

    [Fact]
    public void NoComposeLocksTypeVersionAndRam()
    {
        var f = Make(new Dictionary<string, string> { ["view-distance"] = "10" });

        Assert.Equal(Locks.NeedsCompose, Field(f, "type").Lock);
        Assert.Equal(Locks.NeedsCompose, Field(f, "version").Lock);
        Assert.Equal(Locks.NeedsCompose, Field(f, "ram").Lock);
    }

    [Fact]
    public void RunningChangeLocksTypeAndVersion()
    {
        var f = Make(status: new StatusReply { State = "online", Busy = "changing version" });

        Assert.Equal("wait for the change", Field(f, "version").Lock);
        Assert.Null(Field(f, "ram").Lock);
    }

    [Fact]
    public void SettingsLockLiveWithTheSwitchAndTheStatus()
    {
        var f = Make();
        var enforce = f.Entries.Single(e => e.Field.Id == "enforce-whitelist").Setting;
        var type = f.Entries.Single(e => e.Field.Id == "type").Setting;
        Assert.True(enforce.Enabled);
        Assert.Null(type.Reason);

        f.Apply(new Dictionary<string, string> { ["white-list"] = "false" });
        f.Status = new StatusReply { State = "online", Version = "1.21.4", BackupRunning = true };

        Assert.False(enforce.Enabled);
        Assert.Equal("turn the whitelist on", enforce.Reason);
        Assert.Equal("wait for the backup", type.Reason);
        Assert.Equal("wait for the backup", Field(f, "type").Lock);
    }

    [Fact]
    public void BackupAfterTheEditRefusesTheVersionNotTheRest()
    {
        var edits = new Dictionary<string, string> { ["version"] = "1.21.5", ["view-distance"] = "16" };
        var running = new StatusReply { State = "online", Version = "1.21.4", BackupRunning = true };
        var web = Make(status: running);
        web.Apply(edits);
        var idle = Make();
        idle.Apply(edits);
        Assert.Null(idle.LockedEdit);

        idle.Status = running;

        Assert.Equal("Version: wait for the backup", web.LockedEdit);
        Assert.Equal("Version: wait for the backup", idle.LockedEdit);
        web.Apply(new Dictionary<string, string> { ["version"] = "1.21.4", ["view-distance"] = "16" });
        Assert.Null(web.LockedEdit);
    }

    [Fact]
    public void EditUnderASwitchThatWentOffIsNotRefused()
    {
        var f = Make();

        f.Apply(new Dictionary<string, string> { ["enforce-whitelist"] = "true", ["white-list"] = "false" });

        Assert.Null(f.LockedEdit);
        Assert.Equal(2, f.Check().Changes.Length);
    }

    [Fact]
    public void PendingPairsTheChangedSettingsWithTheirCommand()
    {
        var f = Make();
        f.Apply(new Dictionary<string, string> { ["view-distance"] = "16" });

        var (settings, words) = Assert.Single(f.Pending());
        Assert.Equal("View distance", settings[0].Label);
        Assert.Equal(["props-set", "view-distance", "16"], words);
    }

    [Fact]
    public void RulesNoteFollowsTheServer()
    {
        var f = Make();
        Assert.Equal("Rules are set right away.", f.RulesNote);

        f.Status = new StatusReply { State = "asleep" };
        Assert.Equal("Server is asleep: rules are set at the next start.", f.RulesNote);
    }

    [Fact]
    public void ValuesMakeChangesRestartAndCommands()
    {
        var f = Make();
        f.Apply(new Dictionary<string, string> { ["view-distance"] = "16", ["gameplay:keep-inventory"] = "false", ["difficulty"] = "hard", ["view-distance:junk"] = "1" });
        var check = f.Check();

        Assert.Equal(3, check.Changes.Length);
        Assert.True(check.Restart);
        Assert.Contains(f.Pending(), p => p.Words.SequenceEqual(["props-set", "view-distance", "16"]));
        Assert.Contains(f.Pending(), p => p.Words.SequenceEqual(["gameplay-set", "keep-inventory", "false"]));
    }

    [Fact]
    public void JunkAndOutOfRangeNumbersKeepTheSavedValueWithAnError()
    {
        var f = Make();
        var ram = Field(f, "ram").Value;
        f.Apply(new Dictionary<string, string> { ["view-distance"] = "abc", ["ram"] = "500" });

        Assert.Equal("12", Field(f, "view-distance").Value);
        Assert.Equal(ram, Field(f, "ram").Value);
        Assert.Equal(["ram", "view-distance"], f.Check().Errors.Keys.Order());
        Assert.Equal("RAM (GB): 1 to 99", f.FirstError);
    }

    [Fact]
    public void TypeAndVersionGoOutAsOneCommand()
    {
        var f = Make();
        f.Apply(new Dictionary<string, string> { ["type"] = "Fabric", ["version"] = " 1.21.5 " });

        Assert.Equal([["set-type-version", "FABRIC", "1.21.5"]], f.Pending().Select(p => p.Words));
        Assert.Equal("may break the world", f.Check().FieldWarnings["type"]);
        Assert.True(f.RiskNeedsBackup);
    }

    [Theory]
    [InlineData("26.1.2", "true", "true")]
    [InlineData("1.21.9", "true", "true")]
    [InlineData("1.21.8", "true", "false")]
    public void MovedSwitchesShowTheRuleDefaultNotTheDeadProperty(string version, string commandBlocks, string pvp)
    {
        var f = Make(new(Props) { ["env.VERSION"] = version, ["pvp"] = "false" }, rules: []);

        Assert.Equal((commandBlocks, pvp), (Field(f, "gameplay:enable-command-block").Value, Field(f, "gameplay:pvp").Value));
        f.Apply(new Dictionary<string, string> { ["gameplay:pvp"] = pvp == "true" ? "false" : "true" });
        Assert.Equal([["gameplay-set", "pvp", pvp == "true" ? "false" : "true"]], f.Pending().Select(p => p.Words));
    }

    [Theory]
    [InlineData("PAPER", "26.1.2", "Fabric", true)]
    [InlineData("PAPER", "26.1", "Vanilla", true)]
    [InlineData("PAPER", "LATEST", "Forge", true)]
    [InlineData("PAPER", "1.21.11", "Fabric", false)]
    [InlineData("FABRIC", "26.1.2", "Paper", false)]
    [InlineData("VANILLA", "26.1.2", "Fabric", false)]
    public void LeavingPaperFrom261WarnsThatItWillNotStart(string from, string version, string to, bool stuck)
    {
        var f = Make(new(Props) { ["env.TYPE"] = from, ["env.VERSION"] = version });
        f.Apply(new Dictionary<string, string> { ["type"] = to });

        Assert.Equal(stuck, f.Check().FieldWarnings["type"].Contains("probably not start", StringComparison.Ordinal));
    }

    [Fact]
    public void DowngradeWantsTheWorldNameTyped()
    {
        var f = Make();
        f.Apply(new Dictionary<string, string> { ["version"] = "1.20.6" });
        var up = Make();
        up.Apply(new Dictionary<string, string> { ["version"] = "1.21.5" });

        Assert.Equal("Notchland", f.Check().Typed);
        Assert.Null(up.Check().Typed);
    }

    [Fact]
    public void RiskyValueWarnsAndChoiceIgnoresCase()
    {
        var f = Make();
        f.Apply(new Dictionary<string, string> { ["white-list"] = "false", ["gamemode"] = "CREATIVE" });
        var check = f.Check();

        Assert.Equal("anyone who finds the server can join", check.FieldWarnings["white-list"]);
        Assert.Single(check.Warnings);
        Assert.Equal("creative", Field(f, "gamemode").Value);
    }

    [Fact]
    public void RulesFailureLeavesANoteAndNoFields()
    {
        var f = new ServerForm(Props, null, null, "boom");

        Assert.Equal("Could not read the rules: boom", f.Groups[^1].Note);
        Assert.DoesNotContain(f.Fields, x => x.Group == "gameplay");
    }

    [Fact]
    public void WebLeavesOutWhatTheVersionDoesNotHave()
    {
        var f = Make(rules: new Dictionary<string, string> { ["spawn-phantoms"] = "unavailable" });
        var shown = f.Shown.Select(x => x.Id).ToList();

        Assert.DoesNotContain("spawn-animals", shown);
        Assert.DoesNotContain("gameplay:spawn-phantoms", shown);
        Assert.DoesNotContain(f.Palette("server"), p => p.Id == "spawn-animals");
        Assert.Contains("max-tick-time", shown);
        Assert.Contains("version", Make(new Dictionary<string, string> { ["view-distance"] = "10" }).Shown.Select(x => x.Id));
        Assert.Null(f.VersionNote);
    }

    [Fact]
    public void OldVersionKeepsTheContainerSettingsAndANoteInTheWeb()
    {
        var f = Make(new Dictionary<string, string>(Props) { ["env.VERSION"] = "1.19.4" });

        Assert.Equal(["type", "version", "ram", "chat-reports"], f.Shown.Select(x => x.Id));
        Assert.Contains(Locks.FromProps, f.VersionNote, StringComparison.Ordinal);
    }

    [Fact]
    public void EndSwitchSavesThroughEndSetAndLocksOffPaper()
    {
        var f = Make(new Dictionary<string, string>(Props) { ["allow-end"] = "true" });
        Assert.Equal("true", Field(f, "allow-end").Value);
        Assert.Null(Field(f, "allow-end").Lock);
        f.Apply(new Dictionary<string, string> { ["allow-end"] = "false" });
        Assert.Contains(f.Check().Changes, c => c.Contains("The End", StringComparison.Ordinal));
        Assert.Equal(Locks.OnlyPaper, Field(Make(new Dictionary<string, string>(Props) { ["env.TYPE"] = "VANILLA" }), "allow-end").Lock);
    }

    [Fact]
    public void FieldNamesWhatItDependsOn()
    {
        var f = Make();

        Assert.Equal("white-list", Field(f, "enforce-whitelist").Under);
        Assert.Equal("max-tick-time:on", Field(f, "max-tick-time").Under);
        Assert.Null(Field(f, "white-list").Under);
        Assert.Equal("web-reach", new McwodForm(new() { Servers = [new()] }).Fields.Single(x => x.Id == "web-password").Under);
    }

    [Fact]
    public void UnavailableRuleIsLockedWithTheVersion()
    {
        var f = Make(rules: new Dictionary<string, string> { ["players-sleeping-percentage"] = "unavailable" });

        Assert.Equal("not in 1.21.4", Field(f, "gameplay:players-sleeping-percentage").Lock);
    }

    private static ServerForm Make(Dictionary<string, string>? props = null, StatusReply? status = null, Dictionary<string, string>? rules = null) =>
        new(props ?? Props, status ?? new StatusReply { State = "online", Version = "1.21.4" }, rules ?? new Dictionary<string, string> { ["keep-inventory"] = "true", ["fire-spread-radius"] = "unavailable" });

    private static FormField Field(ServerForm f, string id) => f.Fields.Single(x => x.Id == id);
}
