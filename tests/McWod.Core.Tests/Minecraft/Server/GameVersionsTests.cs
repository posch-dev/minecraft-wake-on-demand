using System.Net;
using McWod.Core;
using McWod.Core.Tests.Worlds.Modrinth;
using McWod.Minecraft.Server;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Minecraft.Server;

public sealed class GameVersionsTests
{
    private const string Mojang = """{"latest":{"release":"26.3"},"versions":[{"id":"26.4-snapshot-10","type":"snapshot"},{"id":"26.3","type":"release"},{"id":"1.21.11","type":"release"},{"id":"1.21.11-rc1","type":"release"},{"id":"1.21","type":"release"},{"id":"1.7.10","type":"release"},{"id":"1.7.9","type":"release"},{"id":"24w14a","type":"snapshot"},{"id":"b1.7.3","type":"old_beta"}]}""";
    private const string Paper = """{"project":{"id":"paper"},"versions":{"1.21":["1.21.4","1.21.4-rc3","1.21"],"1.7":["1.7.10"],"26.1":["26.1.2","26.1.1"]}}""";
    private const string Fabric = """[{"version":"26.4-snapshot-10","stable":false},{"version":"1.21.4","stable":true},{"version":"1.20.1","stable":true},{"version":"1.20-pre1","stable":false}]""";

    [Theory]
    [InlineData("Paper 1.21.4", "1.21.4")]
    [InlineData("1.21.11", "1.21.11")]
    [InlineData("LATEST", null)]
    [InlineData("25w44a", null)]
    public void ParsesVersion(string name, string? expected) => Assert.Equal(expected is null ? null : Version.Parse(expected), GameVersions.ParseVersion(name));

    [Theory]
    [InlineData("VANILLA", Mojang, new[] { "LATEST", "26.3", "1.21.11", "1.21", "1.7.10" })]
    [InlineData("FORGE", Mojang, new[] { "LATEST", "26.3", "1.21.11", "1.21", "1.7.10" })]
    [InlineData("PAPER", Paper, new[] { "LATEST", "26.1.2", "26.1.1", "1.21.4", "1.21", "1.7.10" })]
    [InlineData("FABRIC", Fabric, new[] { "LATEST", "1.21.4", "1.20.1" })]
    public async Task KeepsReleasesNewestFirst(string type, string json, string[] expect)
    {
        var versions = new GameVersions(new HttpClient(new ModrinthApi(_ => json)));
        Assert.Equal(expect, await versions.ListAsync(type));
    }

    [Theory]
    [InlineData("PAPER", "26.1", true)]
    [InlineData("PAPER", "26.1.2", false)]
    [InlineData("PAPER", "LATEST", false)]
    [InlineData("VANILLA", "1.21.11", false)]
    public async Task RefusesAVersionTheTypeDoesNotHave(string type, string version, bool refused)
    {
        var versions = new GameVersions(new HttpClient(new ModrinthApi(u => u.Contains("papermc", StringComparison.Ordinal) ? Paper : Mojang)));
        Assert.Equal(refused, await versions.RefuseAsync(type, version) is not null);
    }

    [Fact]
    public async Task UnreachableListRefusesNothing()
    {
        var versions = new GameVersions(new HttpClient(new ModrinthApi(_ => string.Empty, HttpStatusCode.BadGateway)));
        Assert.Null(await versions.RefuseAsync("PAPER", "26.1"));
    }

    [Fact]
    public void TypesShareOrSplitTheirList()
    {
        Assert.Equal(GameVersions.UrlFor("VANILLA"), GameVersions.UrlFor("FORGE"));
        Assert.NotEqual(GameVersions.UrlFor("VANILLA"), GameVersions.UrlFor("PAPER"));
        Assert.NotEqual(GameVersions.UrlFor("PAPER"), GameVersions.UrlFor("FABRIC"));
    }

    [Fact]
    public async Task SecondAskComesFromMemory()
    {
        var api = new ModrinthApi(_ => Mojang);
        var versions = new GameVersions(new HttpClient(api));
        await versions.ListAsync("VANILLA");
        await versions.ListAsync("FORGE");
        Assert.Single(api.Requests);
    }

    [Fact]
    public async Task ListIsFetchedAgainAfterAnHour()
    {
        var api = new ModrinthApi(_ => Mojang);
        var time = new FakeTimeProvider();
        var versions = new GameVersions(new HttpClient(api), time);
        await versions.ListAsync("VANILLA");
        time.Advance(TimeSpan.FromMinutes(59));
        await versions.ListAsync("VANILLA");
        Assert.Single(api.Requests);
        time.Advance(TimeSpan.FromMinutes(2));
        await versions.ListAsync("VANILLA");
        Assert.Equal(2, api.Requests.Count);
    }

    [Fact]
    public async Task LastGoodListStaysWhenTheSourceIsDown()
    {
        var down = false;
        var time = new FakeTimeProvider();
        var versions = new GameVersions(new HttpClient(new ModrinthApi(_ => down ? "not json" : Mojang)), time);
        var good = await versions.ListAsync("VANILLA");
        down = true;
        time.Advance(TimeSpan.FromHours(2));
        Assert.Equal(good, await versions.ListAsync("VANILLA"));
    }

    [Fact]
    public async Task ListSurvivesARestartWithoutInternet()
    {
        var dir = Directory.CreateTempSubdirectory("mcwod-versions").FullName;
        try
        {
            var time = new FakeTimeProvider();
            var good = await new GameVersions(new HttpClient(new ModrinthApi(_ => Mojang)), time, dir).ListAsync("VANILLA");
            time.Advance(TimeSpan.FromDays(3));
            var offline = new GameVersions(new HttpClient(new ModrinthApi(_ => string.Empty, HttpStatusCode.BadGateway)), time, dir);
            Assert.Equal(good, await offline.ListAsync("VANILLA"));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData("not json", HttpStatusCode.OK)]
    [InlineData("{}", HttpStatusCode.OK)]
    [InlineData("", HttpStatusCode.BadGateway)]
    public async Task OddAnswerIsABackendError(string body, HttpStatusCode status)
    {
        var versions = new GameVersions(new HttpClient(new ModrinthApi(_ => body, status)));
        await Assert.ThrowsAsync<BackendException>(() => versions.ListAsync("VANILLA"));
    }
}
