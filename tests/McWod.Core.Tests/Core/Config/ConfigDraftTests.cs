using McWod.Core;
using McWod.Core.Config;

namespace McWod.Core.Tests.Config;

public class ConfigDraftTests
{
    [Fact]
    public void GoodDraftChecks() => Assert.Null(Good().Check());

    [Theory]
    [InlineData("Ip", "nope", "ip")]
    [InlineData("Mac", "", "mac is missing")]
    [InlineData("Mac", "zz:bb:cc:dd:ee:ff", "MAC address")]
    [InlineData("SshUser", " ", "ssh.user")]
    public void BadFieldIsNamed(string field, string value, string expect)
    {
        var d = Good();
        typeof(ConfigDraft).GetProperty(field)!.SetValue(d, value);
        Assert.Contains(expect, d.Check());
    }

    [Fact]
    public void WebPortGoesIntoTheConfig()
    {
        var d = Good();
        d.WebPort = 30000;
        Assert.Equal(30000, d.ToConfig().Web.Port);
    }

    [Fact]
    public void SleepDefaultsOnAndFollowsTheAnswer()
    {
        var d = Good();
        Assert.True(d.ToConfig().Servers[0].Sleep.Enabled);
        d.SleepEnabled = false;
        Assert.False(d.ToConfig().Servers[0].Sleep.Enabled);
    }

    [Fact]
    public void SleepAnswerIsSuspendWithMinutes()
    {
        var d = Good();
        d.SleepIdleMinutes = 25;
        var s = ConfigLoader.Parse(d.ToYaml(), _ => null).Servers[0].Sleep;
        Assert.Equal("suspend", s.Mode);
        Assert.Equal(25, s.IdleMinutes);
    }

    [Fact]
    public void ProblemsNameTheField()
    {
        Assert.Empty(Good().Problems());
        var d = new ConfigDraft { Ip = "10.0.0", Mac = "xx", SleepIdleMinutes = 0, DuckDnsEnabled = true, DuckDnsDomain = "a.b" };
        Assert.Equal(["ip", "mac", "user", "minutes", "domain", "token"], d.Problems().Keys);
        d.SleepEnabled = false;
        d.DuckDnsEnabled = false;
        Assert.Equal(["ip", "mac", "user"], d.Problems().Keys);
    }

    [Fact]
    public void SshPortGoesIntoTheConfigAndMustBeValid()
    {
        var d = Good();
        d.SshPort = 2222;
        Assert.Equal(2222, ConfigLoader.Parse(d.ToYaml(), _ => null).Servers[0].Ssh.Port);
        d.SshPort = 0;
        Assert.Equal(["port"], d.Problems().Keys);
    }

    [Fact]
    public void DuckDnsNeedsSubdomainAndToken()
    {
        var d = Good();
        d.DuckDnsEnabled = true;
        Assert.Contains("duckdns", d.Check());
        d.DuckDnsDomain = "x.duckdns.org";
        d.DuckDnsToken = "t";
        Assert.Contains("dot", d.Check());
        d.DuckDnsDomain = "x";
        Assert.Null(d.Check());
    }

    [Fact]
    public void YamlRoundtripsThroughLoader()
    {
        var d = Good();
        d.DuckDnsEnabled = true;
        d.DuckDnsDomain = "mine";
        d.DuckDnsToken = "tok";
        var c = ConfigLoader.Parse(d.ToYaml(), _ => null);
        Assert.Equal("192.168.1.50", c.Servers[0].Ip);
        Assert.Equal("me", c.Servers[0].Ssh.User);
        Assert.Equal("mine", c.DuckDns.Domain);
        Assert.Equal(90, c.Servers[0].Timeouts.Boot);
    }

    [Fact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void SaveIsOwnerOnlyAndNeverOverwrites()
    {
        var dir = Directory.CreateTempSubdirectory("mcwod-draft").FullName;
        var path = Path.Combine(dir, "config.yml");
        try
        {
            Assert.Null(Good().Save(path));
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
            Assert.Contains("already exists", Assert.Throws<ConfigException>(() => Good().Save(path)).Message);
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead);
            File.WriteAllText(path, "old");
            var old = Good().Save(path, overwrite: true)!;
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(old));
            Assert.Equal("old", File.ReadAllText(old));
            Assert.Equal("192.168.1.50", ConfigLoader.Load(path).Servers[0].Ip);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task SaveWaitsForTheOtherWriter()
    {
        var dir = Directory.CreateTempSubdirectory("mcwod-draft").FullName;
        var path = Path.Combine(dir, "config.yml");
        try
        {
            Task save;
            using (FileLock.Take(path))
            {
                save = Task.Run(() => Good().Save(path));
                await Task.Delay(200);
                Assert.False(File.Exists(path));
            }

            await save;
            Assert.True(File.Exists(path));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static ConfigDraft Good() => new() { Ip = "192.168.1.50", Mac = "aa:bb:cc:dd:ee:ff", SshUser = "me" };
}
