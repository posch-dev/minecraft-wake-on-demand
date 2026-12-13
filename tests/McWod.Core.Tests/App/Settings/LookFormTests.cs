using McWod.App.Settings;
using McWod.Core.Config;
using McWod.Core.Look;

namespace McWod.Core.Tests.App.Settings;

public class LookFormTests
{
    [Fact]
    public void FreshFormHasNoChanges()
    {
        var f = new LookForm(Config());

        Assert.Empty(f.Check().Changes);
        Assert.Equal("symbols", f.Fields.Single(x => x.Id == "badge").Value);
        Assert.Equal("per-state", f.Fields.Single(x => x.Id == "motd-mode").Value);
    }

    [Fact]
    public void PaletteHasOneEntryPerFieldWithTheGroupTitle()
    {
        var f = new LookForm(Config());

        var badge = f.Palette("look").Single(x => x.Id == "badge");

        Assert.Equal(f.Fields.Count, f.Palette("look").Count);
        Assert.Equal(("look", f.Groups.Single(g => g.Id == f.Fields.Single(x => x.Id == "badge").Group).Title), (badge.Page, badge.Group));
    }

    [Fact]
    public void EditsLandInTheConfigAndKeepHexColoursAndClicks()
    {
        var c = Config();
        c.Servers[0].Motd.Online = """{"text":"","extra":[{"text":"Hi","color":"#ff8800","clickEvent":{"action":"open_url","value":"https://example.org"}}]}""";
        var f = new LookForm(c);
        f.Apply(new Dictionary<string, string> { ["badge"] = "dots", ["badge-dot"] = "true", ["badge-corner"] = "top-left", ["motd-mode"] = "same", ["motd-asleep"] = "§7zzz" });
        var written = Config();
        written.Servers[0].Motd.Online = c.Servers[0].Motd.Online;
        f.Write(written);

        var look = written.Servers[0].Look;
        Assert.Equal(("dots", true, "top-left", "same"), (look.Badge, look.BadgeOnlineDot, look.BadgeCorner, look.MotdMode));
        Assert.Equal(c.Servers[0].Motd.Online, written.Servers[0].Motd.Online);
        Assert.Contains("zzz", written.Servers[0].Motd.Sleeping, StringComparison.Ordinal);
        Assert.False(f.Check().Restart);
    }

    [Fact]
    public void UnknownChoiceIsIgnoredAndDependentsPointAtTheirSwitch()
    {
        var f = new LookForm(Config());
        f.Apply(new Dictionary<string, string> { ["badge"] = "sparkles" });

        Assert.Equal("symbols", f.Look.Badge);
        Assert.Equal("set the badge style to dots", f.Fields.Single(x => x.Id == "badge-dot").Lock);
        Assert.Null(f.Fields.Single(x => x.Id == "badge-corner").Lock);
        f.Apply(new Dictionary<string, string> { ["badge"] = "none", ["motd-mode"] = "same" });
        Assert.Equal("pick a badge style", f.Fields.Single(x => x.Id == "badge-corner").Lock);
        Assert.Equal("same MOTD in every state", f.Check().Locks["motd-asleep"]);
    }

    [Fact]
    public void MotdFollowsTheMode()
    {
        var f = new LookForm(Config());
        f.Apply(new Dictionary<string, string> { ["motd-online"] = "up", ["motd-asleep"] = "zzz", ["motd-waking"] = "brr" });
        Assert.Equal(["zzz", "brr", "up"], new[] { f.Motd(IconState.Asleep), f.Motd(IconState.Waking), f.Motd(IconState.Online) });

        f.Apply(new Dictionary<string, string> { ["motd-mode"] = "same" });
        Assert.Equal("up", f.Motd(IconState.Asleep));
    }

    private static McWodConfig Config() => new() { Servers = [new ServerConfig()] };
}
