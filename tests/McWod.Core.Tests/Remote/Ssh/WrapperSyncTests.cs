using McWod.Remote.Ssh;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.Core.Tests.Remote.Ssh;

public sealed class WrapperSyncTests
{
    [Fact]
    public async Task DevBuildAsksNothing()
    {
        var ssh = new FakeSshRunner("0.0.0");
        await new WrapperSync(ssh, "0.0.0", NullLogger.Instance).RunAsync();
        Assert.Empty(ssh.Sent);
    }

    [Theory]
    [InlineData("1.2.0")]
    [InlineData("1.3.0")]
    public async Task SameOrNewerScriptStays(string have)
    {
        var ssh = new FakeSshRunner(have);
        var s = new WrapperSync(ssh, "1.2.0", NullLogger.Instance);
        await s.RunAsync();
        Assert.Equal(["version"], ssh.Sent);
        Assert.Null(s.Problem);
    }

    [Fact]
    public async Task OlderScriptRenewsItself()
    {
        var ssh = new FakeSshRunner();
        ssh.Script.Enqueue(() => new SshResult(0, "0.0.0"));
        ssh.Script.Enqueue(() => new SshResult(0, "wrapper 1.2.0"));
        var s = new WrapperSync(ssh, "1.2.0", NullLogger.Instance);
        await s.RunAsync();
        Assert.Equal(["version", "self-update 1.2.0"], ssh.Sent);
        Assert.Null(s.Problem);
    }

    [Theory]
    [InlineData(2, "mcwod: unknown command", 0, "", "too old to renew itself")]
    [InlineData(0, "1.1.0", 1, "mcwod: download of checksums.txt failed, the old script stays", "download of checksums.txt failed")]
    [InlineData(0, "1.1.0", 0, "compose kept: docker-compose.yml was changed by hand, McWOD's new one is not used\nwrapper 1.2.0", "changed by hand")]
    public async Task TroubleOnlyShowsUp(int exit, string version, int updateExit, string update, string problem)
    {
        var ssh = new FakeSshRunner();
        ssh.Script.Enqueue(() => new SshResult(exit, version));
        ssh.Script.Enqueue(() => new SshResult(updateExit, update));
        var s = new WrapperSync(ssh, "1.2.0", NullLogger.Instance);
        await s.RunAsync();
        Assert.Contains(problem, s.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoConnectionDoesNotThrow()
    {
        var s = new WrapperSync(new FakeSshRunner { Throw = new SshFailedException("no route") }, "1.2.0", NullLogger.Instance);
        await s.RunAsync();
        Assert.Contains("no route", s.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void SetupWritesTheVersionIntoTheScript() =>
        Assert.Contains($"\nversion={SshSetup.Version}\n", SshSetup.Wrapper(), StringComparison.Ordinal);
}
