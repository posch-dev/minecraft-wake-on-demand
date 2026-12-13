using McWod.App.Control;

namespace McWod.Core.Tests.App.Control;

public sealed class OverviewTests
{
    [Fact]
    public void NoConfigPointsToSetup() =>
        Assert.Contains("sudo mcwod setup", Overview.Text(OverviewConfig.Missing, null, 28565, false, []));

    [Fact]
    public void NoConfigInContainerSaysCompose()
    {
        var t = Overview.Text(OverviewConfig.Missing, null, 28565, false, [], container: true);

        Assert.Contains("docker compose run --rm mcwod setup", t);
        Assert.DoesNotContain("sudo", t);
    }

    [Fact]
    public void ServiceOffSaysHowToStartIt()
    {
        var t = Overview.Text(OverviewConfig.Ok, null, 28565, false, []);

        Assert.Contains("not running", t);
        Assert.Contains("systemctl enable --now mcwod", t);
    }

    [Fact]
    public void RunningShowsStateAndWebAddresses()
    {
        var s = new StatusReply { Server = "main", State = "Running", Players = ["Notch"] };

        var t = Overview.Text(OverviewConfig.Ok, s, 28565, false, ["192.168.1.50"]);

        Assert.Contains("main: Running", t);
        Assert.Contains("players: Notch", t);
        Assert.Contains("http://192.168.1.50:28565", t);
        Assert.DoesNotContain("192.168", Overview.Text(OverviewConfig.Ok, s, 28565, true, ["192.168.1.50"]));
    }

    [Theory]
    [InlineData(true, true, OverviewConfig.Missing)]
    [InlineData(true, false, OverviewConfig.Unreadable)]
    [InlineData(false, false, OverviewConfig.Missing)]
    [InlineData(false, true, OverviewConfig.Missing)]
    public void NoConfigIsUnreadableOnlyForNonRootWithInstalledService(bool service, bool root, OverviewConfig expected) =>
        Assert.Equal(expected, Overview.WhenNoConfigFound(service, root));

    [Fact]
    public void BrokenConfigShowsTheError()
    {
        var t = Overview.Text(OverviewConfig.Broken, null, 28565, false, [], "port must be 1024-65535");

        Assert.Contains("broken: port must be 1024-65535", t);
        Assert.DoesNotContain("not set up", t);
    }

    [Fact]
    public void UnreadableConfigAsksForSudo()
    {
        var t = Overview.Text(OverviewConfig.Unreadable, null, 28565, false, []);

        Assert.Contains("Run: sudo mcwod", t);
        Assert.DoesNotContain("not set up", t);
    }

    [Fact]
    public void ServiceOffInContainerSaysCompose()
    {
        var t = Overview.Text(OverviewConfig.Ok, null, 28565, false, [], container: true);

        Assert.Contains("docker compose up -d", t);
        Assert.DoesNotContain("systemctl", t);
    }
}
