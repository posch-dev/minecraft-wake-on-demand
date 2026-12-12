using McWod.Core.Tests.Remote.Ssh;
using McWod.Core.Tests.Worlds.Modrinth;
using McWod.Minecraft.Server;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Worlds.Admin;

public sealed class JavaForVersionTests
{
    private const string Manifest = """{"versions":[{"id":"27.1","type":"release","url":"https://piston-meta.mojang.com/v1/27.1.json"},{"id":"1.21.4","type":"release","url":"https://piston-meta.mojang.com/v1/1.21.4.json"}]}""";

    [Theory]
    [InlineData("27.1", "set-version 27.1 27")]
    [InlineData("1.21.4", "set-version 1.21.4 21")]
    [InlineData("1.21.3", "set-version 1.21.3")]
    [InlineData("LATEST", "set-version LATEST")]
    public async Task SetVersionCarriesMojangsJava(string version, string sent)
    {
        var (admin, ssh) = Make();
        await admin.ChangeAsync("set-version", [version]);
        Assert.Equal(sent, ssh.Sent[^1]);
    }

    [Fact]
    public async Task WorldWithAVersionCarriesItToo()
    {
        var (admin, ssh) = Make();
        await admin.ChangeAsync("world-select", ["b", "mc-version=27.1"]);
        Assert.Equal("world-select b mc-version=27.1 mc-java=27", ssh.Sent[^1]);
    }

    [Fact]
    public async Task WithoutMojangTheWrapperTableDecides()
    {
        var (admin, ssh) = Make(online: false);
        await admin.ChangeAsync("set-version", ["1.21.4"]);
        Assert.Equal("set-version 1.21.4", ssh.Sent[^1]);
    }

    [Fact]
    public async Task JavaLookupGivesUpAfterTenSeconds()
    {
        var time = new FakeTimeProvider();
        var versions = new GameVersions(new HttpClient(new HangingHandler()), time);
        var ask = versions.JavaAsync("1.21.4");
        Assert.False(ask.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(11));
        Assert.Null(await ask);
    }

    private static string Answer(string url) => url.Contains("version_manifest", StringComparison.Ordinal) ? Manifest : url.Contains("27.1", StringComparison.Ordinal) ? """{"javaVersion":{"majorVersion":27}}""" : """{"javaVersion":{"majorVersion":21}}""";

    private static (ServerAdmin Admin, FakeSshRunner Ssh) Make(bool online = true)
    {
        var ssh = new FakeSshRunner("ok");
        var http = new HttpClient(new ModrinthApi(online ? Answer : _ => "not json"));
        return (new ServerAdmin(ssh, new FakeBackend(), versions: new GameVersions(http)), ssh);
    }

    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage();
        }
    }
}
