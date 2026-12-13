using McWod.App.Settings;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Host.Net;

namespace McWod.Core.Tests.App.Settings;

public class McwodFormTests
{
    [Fact]
    public void FreshFormHasNoChanges()
    {
        var f = new McwodForm(Config());

        Assert.Empty(f.Check().Changes);
        Assert.Equal("28565", f.Fields.Single(x => x.Id == "web-port").Value);
    }

    [Fact]
    public void EditsLandInTheConfigAndNeedARestartWhenMarked()
    {
        var f = new McwodForm(Config());
        f.Apply(new Dictionary<string, string> { ["web-port"] = "8080", ["boot"] = "99", ["hostnames"] = "a.example.org, b.example.org" });
        var c = Config();
        f.Write(c);

        Assert.Equal(8080, c.Web.Port);
        Assert.Equal(99, c.Servers[0].Timeouts.Boot);
        Assert.Equal(["a.example.org", "b.example.org"], c.Watcher.AllowedHostnames);
        Assert.Equal(3, f.Check().Changes.Length);
        Assert.True(f.Check().Restart);
    }

    [Fact]
    public void HandMadeOverlapSavesUntilAWindowIsEdited()
    {
        static McWodConfig Overlapping()
        {
            var c = Config();
            c.Servers[0].Schedules = [new() { Mode = "on", From = "18:00", To = "19:00" }, new() { Mode = "off", From = "17:00", To = "20:00" }];
            return c;
        }

        var other = new McwodForm(Overlapping());
        other.Apply(new Dictionary<string, string> { ["boot"] = "99" });
        other.Write(Overlapping());

        var window = new McwodForm(Overlapping());
        window.Apply(new Dictionary<string, string> { ["forced-off"] = "16:00-21:00" });
        Assert.Throws<ConfigException>(() => window.Write(Overlapping()));
    }

    [Fact]
    public void ListEditsKeepNamesSavedElsewhereMeanwhile()
    {
        var start = Config();
        start.Watcher.AllowedHostnames = ["a.example.org", "b.example.org"];
        var f = new McwodForm(start);
        f.Apply(new Dictionary<string, string> { ["hostnames"] = "b.example.org, c.example.org" });
        var c = Config();
        c.Watcher.AllowedHostnames = ["a.example.org", "b.example.org", "web.example.org"];
        f.Write(c);

        Assert.Equal(["b.example.org", "web.example.org", "c.example.org"], c.Watcher.AllowedHostnames);
    }

    [Fact]
    public void ListEditsOfAnOlderPageKeepNamesSavedSince()
    {
        var c = Config();
        c.Watcher.AllowedHostnames = ["a.example.org", "b.example.org", "web.example.org"];
        c.Transfer.LocalNetworks = ["10.0.0.0/8"];
        var f = new McwodForm(c);
        f.Apply(new Dictionary<string, string> { ["hostnames"] = "b.example.org, c.example.org", ["transfer-nets"] = "192.168.1.0/24" }, new Dictionary<string, string> { ["hostnames"] = "a.example.org, b.example.org", ["transfer-nets"] = string.Empty });
        f.Write(c);

        Assert.Equal(["b.example.org", "web.example.org", "c.example.org"], c.Watcher.AllowedHostnames);
        Assert.Equal(["10.0.0.0/8", "192.168.1.0/24"], c.Transfer.LocalNetworks);
        Assert.Contains("Allowed hostnames: a.example.org, b.example.org, web.example.org -> b.example.org, web.example.org, c.example.org", f.Check().Changes);
    }

    [Fact]
    public void MergeIgnoresCaseAndAddsNothingTwice()
    {
        List<string> list = ["GRONKH", "Dner"];
        McwodForm.Merge(list, new Setting<string>("Never wake", "Gronkh, Zombey") { Value = "Zombey, dner, Notch" });

        Assert.Equal(["Dner", "Notch"], list);
    }

    [Fact]
    public void PasswordSwitchIsLanOnlyAndWarnsWhenOff()
    {
        var f = new McwodForm(Config());
        var password = f.Entries.Single(e => e.Field.Id == "web-password").Setting;
        Assert.True(password.Enabled);
        Assert.Null(password.Warning);

        f.Apply(new Dictionary<string, string> { ["web-password"] = "off" });
        Assert.NotNull(password.Warning);

        f.Apply(new Dictionary<string, string> { ["web-reach"] = "localhost" });
        Assert.False(password.Enabled);
        Assert.Equal("only for LAN access", password.Reason);
        Assert.Null(password.Warning);
        Assert.True(f.Check().Restart);
    }

    [Theory]
    [InlineData(WebConfig.Localhost, false, "web-reach=lan", "Web reachable from")]
    [InlineData(WebConfig.Localhost, true, "web-reach=lan,web-password=false", "Require password")]
    [InlineData(WebConfig.Localhost, true, "web-reach=lan", null)]
    [InlineData(WebConfig.Lan, false, "web-port=8080", null)]
    [InlineData(WebConfig.Lan, false, "web-reach=localhost", null)]
    public void OpeningTheLanWithoutPasswordWarnsOnce(string reach, bool password, string edits, string? warned)
    {
        var c = Config();
        (c.Web.ReachableFrom, c.Web.RequirePassword) = (reach, password);
        var f = new McwodForm(c);

        f.Apply(edits.Split(',').Select(e => e.Split('=')).ToDictionary(e => e[0], e => e[1]));

        Assert.Equal(warned is null ? [] : [warned], f.Check().Warnings.Select(w => w.Split(':')[0]));
    }

    [Fact]
    public void BroadcastAddressLocksUnlessBroadcastIsPicked()
    {
        var f = new McwodForm(Config());
        var address = f.Entries.Single(e => e.Field.Id == "broadcast").Setting;
        Assert.True(address.Enabled);

        f.Apply(new Dictionary<string, string> { ["wol"] = "unicast" });

        Assert.False(address.Enabled);
        Assert.Equal("only for broadcast", address.Reason);
    }

    [Fact]
    public void LiveOnlyChangeNeedsNoRestartAndBadNumbersKeepTheSavedValue()
    {
        var f = new McwodForm(Config());
        var saved = f.Fields.Single(x => x.Id == "boot").Value;
        f.Apply(new Dictionary<string, string> { ["boot"] = "99999", ["junk"] = "x" });

        Assert.False(f.Check().Restart);
        Assert.Equal(saved, f.Fields.Single(x => x.Id == "boot").Value);
        Assert.Equal("1 to 3600", f.Check().Errors["boot"]);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("")]
    [InlineData("99999")]
    public void OutOfRangeNumbersAreErrorsNotClamped(string text)
    {
        var f = new McwodForm(Config());
        f.Apply(new Dictionary<string, string> { ["boot"] = text });

        Assert.True(f.Invalid);
        Assert.StartsWith("Boot timeout (s): ", f.FirstError, StringComparison.Ordinal);
    }

    [Fact]
    public void NumbersInRangeAreNoError()
    {
        var f = new McwodForm(Config());
        f.Apply(new Dictionary<string, string> { ["boot"] = "99" });

        Assert.False(f.Invalid);
        Assert.Empty(f.Check().Errors);
    }

    [Fact]
    public void LogLevelIsAPickThatSavesLive()
    {
        var f = new McwodForm(Config());
        var field = f.Fields.Single(x => x.Id == "log-level");
        Assert.Equal("info", field.Value);
        Assert.Equal(LogEvents.Levels, field.Options);

        f.Apply(new Dictionary<string, string> { ["log-level"] = "debug" });
        var c = Config();
        f.Write(c);

        Assert.Equal("debug", c.Log.Level);
        Assert.False(f.Check().Restart);
    }

    [Fact]
    public void DependentFieldsPointAtTheirSwitch()
    {
        var f = new McwodForm(Config());
        f.Apply(new Dictionary<string, string> { ["sleep"] = "false", ["wol"] = "unicast" });

        Assert.Equal("turn auto sleep on", f.Fields.Single(x => x.Id == "idle").Lock);
        Assert.Equal("only for broadcast", f.Check().Locks["broadcast"]);
        f.Apply(new Dictionary<string, string> { ["sleep"] = "true", ["wol"] = "broadcast" });
        Assert.Null(f.Fields.Single(x => x.Id == "idle").Lock);
        Assert.False(f.Check().Locks.ContainsKey("broadcast"));
        Assert.True(f.Fields.Single(x => x.Id == "duck-token").Secret);
    }

    [Fact]
    public void TokenNeverShowsInTheChangeList()
    {
        var cfg = Config();
        cfg.DuckDns.Enabled = true;
        cfg.DuckDns.Token = "tok-old";
        var f = new McwodForm(cfg);
        f.Apply(new Dictionary<string, string> { ["duck-token"] = "tok-new" });

        Assert.Equal("Token: hidden -> hidden", Assert.Single(f.Check().Changes));
    }

    private static McWodConfig Config() => new() { Servers = [new ServerConfig()] };
}
