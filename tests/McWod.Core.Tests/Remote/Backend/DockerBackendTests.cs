using McWod.Core;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Backend;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Remote.Backend;

public class DockerBackendTests
{
    [Theory]
    [InlineData("start")]
    [InlineData("stop")]
    [InlineData("suspend")]
    public async Task SimpleCommandsSendTheirWord(string word)
    {
        var fake = new FakeSshRunner();
        var b = new DockerBackend(fake);
        await (word switch { "start" => b.StartAsync(), "stop" => b.StopAsync(), _ => b.SuspendAsync() });
        Assert.Equal([word], fake.Sent);
    }

    [Fact]
    public async Task StopAndStartWaitLongerThanOtherCommands()
    {
        var fake = new FakeSshRunner("running");
        var b = new DockerBackend(fake);
        await b.StatusAsync();
        var normal = fake.Limit;
        await b.StopAsync();
        Assert.True(fake.Limit > normal);
        await b.StartAsync();
        Assert.True(fake.Limit >= TimeSpan.FromMinutes(30));
    }

    [Fact]
    public async Task KilledStopIsWarnedAboutAndStillSucceeds()
    {
        var log = new ListLogger<DockerBackend>();
        await new DockerBackend(new FakeSshRunner("killed"), log: log).StopAsync();
        Assert.Contains(log.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning);
    }

    [Fact]
    public async Task KilledAmongComposeLinesIsWarnedAbout()
    {
        var log = new ListLogger<DockerBackend>();
        await new DockerBackend(new FakeSshRunner("killed\n Container mc  Stopped"), log: log).StopAsync();
        Assert.Contains(log.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning);
    }

    [Theory]
    [InlineData("running", ServerStatus.Running)]
    [InlineData("stopped", ServerStatus.Stopped)]
    public async Task StatusParses(string output, ServerStatus expected) =>
        Assert.Equal(expected, await new DockerBackend(new FakeSshRunner(output)).StatusAsync());

    [Fact]
    public async Task StatusUnknownAnswerFails() =>
        await Assert.ThrowsAsync<BackendException>(() => new DockerBackend(new FakeSshRunner("huh")).StatusAsync());

    [Fact]
    public async Task StopOutlastsTheGraceOfTheWrapper()
    {
        var fake = new FakeSshRunner();
        await new DockerBackend(fake).StopAsync();
        Assert.Equal(TimeSpan.FromSeconds(360), fake.Limit);
    }

    [Fact]
    public async Task RconPassesCommandAndReturnsReply()
    {
        var fake = new FakeSshRunner("There are 0 of a max of 20 players online:");
        var reply = await new DockerBackend(fake).RconAsync("list");
        Assert.Equal(["rcon list"], fake.Sent);
        Assert.StartsWith("There are 0", reply, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("list\nstop")]
    public async Task RconRejectsBadInput(string cmd)
    {
        var fake = new FakeSshRunner();
        await Assert.ThrowsAsync<BackendException>(() => new DockerBackend(fake).RconAsync(cmd));
        Assert.Empty(fake.Sent);
    }

    [Fact]
    public async Task NonZeroExitCarriesOutput()
    {
        var e = await Assert.ThrowsAsync<BackendException>(() => new DockerBackend(new FakeSshRunner("no such container", 1)).StartAsync());
        Assert.Contains("no such container", e.Message, StringComparison.Ordinal);
        Assert.Contains("exit 1", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SshFailureBecomesBackendException()
    {
        var fake = new FakeSshRunner() { Throw = new SshFailedException("no route") };
        var e = await Assert.ThrowsAsync<BackendException>(() => new DockerBackend(fake).StopAsync());
        Assert.IsType<SshFailedException>(e.InnerException);
    }
}
