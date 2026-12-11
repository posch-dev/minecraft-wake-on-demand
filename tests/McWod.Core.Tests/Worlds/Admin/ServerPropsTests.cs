using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class ServerPropsTests
{
    [Theory]
    [InlineData("1.20.4", false)]
    [InlineData("1.20.5", true)]
    [InlineData("1.21.11", true)]
    [InlineData("26.1", true)]
    [InlineData("1.7.10", false)]
    public void SupportedFromTwentyFive(string version, bool expected) =>
        Assert.Equal(expected, ServerProps.Supported(Props(("env.VERSION", version)), null));

    [Theory]
    [InlineData("1.21.1", false)]
    [InlineData("1.21.2", true)]
    [InlineData("26.3", true)]
    [InlineData("LATEST", true)]
    public void PauseWhenEmptyFrom1212(string version, bool expected) =>
        Assert.Equal(expected, ServerProps.HasPauseWhenEmpty(Props(("env.VERSION", version)), null));

    [Theory]
    [InlineData("1.21.1", true)]
    [InlineData("1.21.2", false)]
    [InlineData("26.3", false)]
    [InlineData("LATEST", false)]
    public void SpawnFlagsUntil1211(string version, bool expected) =>
        Assert.Equal(expected, ServerProps.HasSpawnFlags(Props(("env.VERSION", version)), null));

    [Fact]
    public void WhitelistFallbackIsOff() => Assert.False(ServerProps.WhitelistDefault);

    [Fact]
    public void SupportedUsesRunningVersionWhenConfiguredIsLatest()
    {
        var props = Props(("env.VERSION", "LATEST"));
        Assert.False(ServerProps.Supported(props, "Paper 1.19.4"));
        Assert.True(ServerProps.Supported(props, "1.21.4"));
        Assert.True(ServerProps.Supported(props, null));
    }

    [Fact]
    public void ComposeIsKnownByEnvVersion()
    {
        Assert.True(ServerProps.IsCompose(Props(("env.VERSION", "1.21.4"))));
        Assert.False(ServerProps.IsCompose(Props(("difficulty", "hard"))));
    }

    [Fact]
    public void VersionTextPrefersConfigured()
    {
        Assert.Equal("1.21.4", ServerProps.VersionText(Props(("env.VERSION", "1.21.4")), "1.21.1"));
        Assert.Equal("1.21.1", ServerProps.VersionText(Props(), "1.21.1"));
        Assert.Equal(string.Empty, ServerProps.VersionText(Props(), null));
    }

    [Fact]
    public void FlagAndNumberFallBack()
    {
        var props = Props(("pvp", "true"), ("max-players", "20"), ("max-tick-time", "-1"), ("view-distance", "x"));
        Assert.True(ServerProps.Flag(props, "pvp", false));
        Assert.True(ServerProps.Flag(props, "missing", true));
        Assert.Equal(20, ServerProps.Number(props, "max-players", 5));
        Assert.Equal(-1, ServerProps.Number(props, "max-tick-time", 60000));
        Assert.Equal(10, ServerProps.Number(props, "view-distance", 10));
        Assert.Equal(7, ServerProps.Number(props, "missing", 7));
    }

    [Theory]
    [InlineData("8G", 8)]
    [InlineData("4096M", 4)]
    [InlineData("G", 4)]
    [InlineData(null, 4)]
    public void GigabytesDefaultsToFour(string? memory, int expected) =>
        Assert.Equal(expected, ServerProps.Gigabytes(memory is null ? Props() : Props(("env.MEMORY", memory))));

    [Theory]
    [InlineData("1.21.4", "1.21.1", true)]
    [InlineData("1.21.1", "1.21.4", false)]
    [InlineData("1.21.4", "1.21.4", false)]
    [InlineData("1.21.4", "LATEST", false)]
    [InlineData("26.1", "1.21.11", true)]
    [InlineData("LATEST", "1.21.4", true)]
    [InlineData("latest", "LATEST", false)]
    public void Downgrade(string from, string to, bool expected) =>
        Assert.Equal(expected, ServerProps.IsDowngrade(from, to));

    private static Dictionary<string, string> Props(params (string, string)[] kv) => kv.ToDictionary(p => p.Item1, p => p.Item2);
}
