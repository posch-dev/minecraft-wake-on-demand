using McWod.Core.Config;

namespace McWod.Core.Tests.Config;

public class SetupSummaryTests
{
    [Fact]
    public void LinesShowAnswersAndOff()
    {
        var d = new ConfigDraft { Ip = " 192.168.1.50 ", Mac = "AA:BB:CC:DD:EE:FF", SshUser = "mc", SleepIdleMinutes = 15, DuckDnsEnabled = true, DuckDnsDomain = "example" };
        var l = SetupSummary.Lines(d, "config.yml", "McWOD access set up");
        Assert.Equal("Server PC    192.168.1.50 (AA:BB:CC:DD:EE:FF)", l[0]);
        Assert.Equal("Sign-in      mc, McWOD access set up", l[1]);
        Assert.Contains("after 15 minutes", l[2], StringComparison.Ordinal);
        Assert.Equal("DuckDNS      example.duckdns.org", l[3]);
        Assert.Equal("Auto Update  on", l[4]);
        Assert.Equal("Saves to     config.yml", l[^1]);

        d.SleepEnabled = false;
        d.DuckDnsEnabled = false;
        l = SetupSummary.Lines(d, "config.yml", "McWOD access NOT set up: bad password");
        Assert.Equal("Sign-in      mc, McWOD access NOT set up: bad password", l[1]);
        Assert.EndsWith("off", l[2], StringComparison.Ordinal);
        Assert.EndsWith("off", l[3], StringComparison.Ordinal);
    }
}
