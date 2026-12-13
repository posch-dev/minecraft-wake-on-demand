using McWod.App.WebLogin;

namespace McWod.Core.Tests.App.WebLogin;

public sealed class SetupLinksTests
{
    [Fact]
    public void ThreeWaysEachWithAndWithoutTokenThenTheTokenAlone()
    {
        var t = SetupLinks.Text(28565, "ABCD-EFGH", ["192.168.1.50"], null, "Gronkh");

        Assert.Equal(
            """
            McWOD web setup is ready. Open it in a browser, three ways:

            On this device
              with token:    http://localhost:28565/?token=ABCD-EFGH
              without token: http://localhost:28565

            In your network
              with token:    http://192.168.1.50:28565/?token=ABCD-EFGH
              without token: http://192.168.1.50:28565

            If it does not open from another device, allow TCP port 28565 in the firewall of this one.

            Over SSH, from your own device
              1. run: ssh -L 28565:localhost:28565 Gronkh@192.168.1.50
              2. open one of:
                 with token:    http://localhost:28565/?token=ABCD-EFGH
                 without token: http://localhost:28565

            The token, if you are asked for it:

            ABCD-EFGH

            """.ReplaceLineEndings("\n"),
            t.ReplaceLineEndings("\n"));
        Assert.DoesNotContain((char)27, t);
    }

    [Fact]
    public void OverSshItPrintsTheTunnelToTheAddressTheClientUsed()
    {
        var t = SetupLinks.Text(30000, "ABCD-EFGH", ["192.168.1.50", "10.0.0.5"], "192.168.1.20 51234 10.0.0.5 22", "Notch");

        Assert.Contains("ssh -L 30000:localhost:30000 Notch@10.0.0.5", t, StringComparison.Ordinal);
        Assert.Contains("http://10.0.0.5:30000/?token=ABCD-EFGH", t, StringComparison.Ordinal);
        Assert.Contains("http://192.168.1.50:30000/?token=ABCD-EFGH", t, StringComparison.Ordinal);
    }

    [Fact]
    public void LocalOnlyShowsNoLanLinkButTheSshCommand()
    {
        var t = SetupLinks.Text(28565, "ABCD-EFGH", ["192.168.1.50"], null, "Notch", localOnly: true);

        Assert.DoesNotContain("192.168.1.50:", t, StringComparison.Ordinal);
        Assert.DoesNotContain("In your network", t, StringComparison.Ordinal);
        Assert.DoesNotContain("firewall", t, StringComparison.Ordinal);
        Assert.Contains("ssh -L 28565:localhost:28565 Notch@192.168.1.50", t, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutLanIpNoNetworkWayAndSshStillThere()
    {
        var t = SetupLinks.Text(28565, "ABCD-EFGH", [], "192.168.1.20", "Dner");

        Assert.DoesNotContain("In your network", t, StringComparison.Ordinal);
        Assert.Contains("Dner@this-device", t, StringComparison.Ordinal);
        Assert.EndsWith("ABCD-EFGH\n", t.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }
}
