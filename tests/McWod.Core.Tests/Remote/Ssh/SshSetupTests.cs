using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Remote.Ssh;

public sealed class SshSetupTests : IDisposable
{
    private readonly string _home = Directory.CreateTempSubdirectory("mcwod-home").FullName;

    public void Dispose() => Directory.Delete(_home, true);

    [Fact]
    public async Task InstallsWrapperEnvAndKeyOnceEvenIfRunTwice()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var key = "ssh-ed25519 AAAAfake mcwod";
        var session = new SshSetupLocalSession(_home);
        var runner = new FakeSshRunner("stopped");
        await SshSetup.InstallAsync(session, runner, key, "my-mc");
        await SshSetup.InstallAsync(session, runner, key, "other");

        var wrapper = Path.Combine(_home, "mcwod", "mcwod-wrapper.sh");
        Assert.StartsWith("#!/bin/sh", File.ReadAllText(wrapper), StringComparison.Ordinal);
        Assert.True(File.GetUnixFileMode(wrapper).HasFlag(UnixFileMode.UserExecute));
        var envPath = Path.Combine(_home, "mcwod", ".env");
        var env = File.ReadAllLines(envPath);
        Assert.Equal(["MC_BACKEND=compose", "MC_CONTAINER=my-mc", "MC_VERSION=LATEST"], env[..3]); // 2nd run keeps it
        Assert.Matches("^RCON_PASSWORD=[A-Za-z0-9]{32}$", env[3]);
        Assert.Equal(4, env.Length);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(envPath));
        Assert.Contains("image: itzg/minecraft-server", File.ReadAllText(Path.Combine(_home, "mcwod", "docker-compose.yml")), StringComparison.Ordinal);
        Assert.DoesNotContain(env[3][14..], string.Join('\n', session.Commands), StringComparison.Ordinal);
        Assert.Matches("^compose [0-9]+ [0-9]+\ndata\nenv\n$", File.ReadAllText(Path.Combine(_home, "mcwod", ".mcwod-own")));
        var auth = Path.Combine(_home, ".ssh", "authorized_keys");
        Assert.Equal($"command=\"{wrapper}\",restrict {key}\n", File.ReadAllText(auth));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(auth));
        Assert.Equal(["status", "status"], runner.Sent);
        Assert.All(session.Commands, c => Assert.True(c.Length < 20_000, "wrapper must go over sftp, not in the command")); // ssh.net refuses ~68 KB packets
        Assert.Contains(session.Uploads, u => u.Path.EndsWith("mcwod-wrapper.sh.new", StringComparison.Ordinal) && u.Size > 20_000);
        Assert.False(File.Exists(wrapper + ".new"));
    }

    [Fact]
    public async Task ExistingFilesStayAndOnlyMissingValuesAreAdded()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var dir = Directory.CreateDirectory(Path.Combine(_home, "mcwod")).FullName;
        File.WriteAllText(Path.Combine(dir, "docker-compose.yml"), "mine\n");
        File.WriteAllText(Path.Combine(dir, ".env"), "RCON_PASSWORD=keep\nMC_TYPE=FABRIC"); // no trailing newline
        await SshSetup.InstallAsync(new SshSetupLocalSession(_home), new FakeSshRunner("stopped"), "ssh-ed25519 AAAAfake mcwod", "mc");
        Assert.Equal("mine\n", File.ReadAllText(Path.Combine(dir, "docker-compose.yml")));
        Assert.False(File.Exists(Path.Combine(dir, ".mcwod-own")));
        Assert.Equal("RCON_PASSWORD=keep\nMC_TYPE=FABRIC\nMC_BACKEND=compose\nMC_CONTAINER=mc\nMC_VERSION=LATEST\n", File.ReadAllText(Path.Combine(dir, ".env")));
    }

    [Fact]
    public async Task UnrestrictedCopyOfTheKeyIsNotDoubled()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Directory.CreateDirectory(Path.Combine(_home, ".ssh"));
        var auth = Path.Combine(_home, ".ssh", "authorized_keys");
        File.WriteAllText(auth, "ssh-ed25519 AAAAfake me@pc\n");
        var e = await Assert.ThrowsAsync<SshFailedException>(() =>
            SshSetup.InstallAsync(new SshSetupLocalSession(_home), new FakeSshRunner("stopped"), "ssh-ed25519 AAAAfake mcwod", "mc"));
        Assert.Contains("without restriction", e.Message, StringComparison.Ordinal);
        Assert.Equal("ssh-ed25519 AAAAfake me@pc\n", File.ReadAllText(auth));
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(0, "weird")]
    [InlineData(255, "mcwod: unknown command")]
    public async Task BadKeyLoginFails(int exit, string output)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        await Assert.ThrowsAsync<SshFailedException>(() =>
            SshSetup.InstallAsync(new SshSetupLocalSession(_home), new FakeSshRunner(output, exit), "ssh-ed25519 AAAAfake mcwod", "mc"));
    }

    [Fact]
    public async Task OddHomeIsRefused()
    {
        var s = new SshSetupScriptedSession(new SshResult(0, "/home/a b"));
        await Assert.ThrowsAsync<SshFailedException>(() => SshSetup.InstallAsync(s, new FakeSshRunner("running"), "k", "mc"));
        Assert.Single(s.Commands); // nothing installed
    }

    [Fact]
    public async Task DockerWithoutRightsIsNamed()
    {
        var s = new SshSetupScriptedSession(new SshResult(0, "/home/a"), new SshResult(0, string.Empty));
        var e = await Assert.ThrowsAsync<SshFailedException>(() => SshSetup.InstallAsync(s, new FakeSshRunner("mcwod: docker does not answer", 1), "k", "mc"));
        Assert.Equal("the login works, but docker does not answer", e.Message);
    }

    [Fact]
    public async Task FailedInstallShowsOutput()
    {
        var s = new SshSetupScriptedSession(new SshResult(0, "/home/a"), new SshResult(1, "base64: not found"));
        var e = await Assert.ThrowsAsync<SshFailedException>(() => SshSetup.InstallAsync(s, new FakeSshRunner("running"), "k", "mc"));
        Assert.Contains("base64: not found", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void QuotesInContainerAreEscaped()
    {
        var c = SshSetup.InstallCommand("/h/mcwod", "a'b", "command=\"x\",restrict ssh-ed25519 AAAA mcwod");
        Assert.Contains("'a'\\''b'", c, StringComparison.Ordinal);
    }
}
