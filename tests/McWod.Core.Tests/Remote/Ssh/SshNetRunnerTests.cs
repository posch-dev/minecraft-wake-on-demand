using McWod.Core.Config;
using McWod.Core.Tests;
using McWod.Remote.Ssh;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.Core.Tests.Remote.Ssh;

public sealed class SshNetRunnerTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-ssh").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task MissingKeyFails()
    {
        var r = new SshNetRunner(new SshConfig { User = "u", KeyPath = Path.Combine(_dir, "nokey") }, "127.0.0.1", NullLogger<SshNetRunner>.Instance, 1);
        var e = await Assert.ThrowsAsync<SshFailedException>(() => r.RunAsync("x", TimeSpan.FromSeconds(2)));
        Assert.Contains("ssh-keygen", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WorldReadableKeyFails()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var key = Path.Combine(_dir, "key");
        await File.WriteAllTextAsync(key, "x");
        File.SetUnixFileMode(key, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead);
        var r = new SshNetRunner(new SshConfig { User = "u", KeyPath = key }, "127.0.0.1", NullLogger<SshNetRunner>.Instance, 1);
        var e = await Assert.ThrowsAsync<SshFailedException>(() => r.RunAsync("x", TimeSpan.FromSeconds(2)));
        Assert.Contains("chmod 600", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DeadPortFails()
    {
        using var dead = new DeadPort();
        var key = Path.Combine(_dir, "key");
        using (var ec = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256))
        {
            await File.WriteAllTextAsync(key, ec.ExportECPrivateKeyPem()); // fresh key each run
        }

        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(key, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        var r = new SshNetRunner(new SshConfig { User = "u", KeyPath = key, KnownHosts = Path.Combine(_dir, "kh"), Port = dead.Number }, "127.0.0.1", NullLogger<SshNetRunner>.Instance);
        var e = await Assert.ThrowsAsync<SshFailedException>(() => r.RunAsync("x", TimeSpan.FromSeconds(2)));
        Assert.Contains("SSH to", e.Message, StringComparison.Ordinal); // got past key load
    }

    [Fact]
    public void ResolvePathTilde()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.Equal(Path.Combine(home, ".ssh", "id_ed25519"), SshNetRunner.ResolvePath(string.Empty, "id_ed25519"));
        Assert.Equal(Path.Combine(home, "k"), SshNetRunner.ResolvePath("~/k", "x"));
        Assert.Equal("/abs/k", SshNetRunner.ResolvePath("/abs/k", "x"));
    }

    [Fact]
    public void UncheckedKeyLogsFingerprint()
    {
        var log = new ListLogger<SshNetRunner>();
        var r = new SshNetRunner(new SshConfig { User = "u", StrictHostKey = "no" }, "127.0.0.1", log);
        byte[] key = [1, 2, 3];
        r.CheckHostKey(Path.Combine(_dir, "kh"), "ssh-ed25519", key);
        var (level, msg) = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warning, level);
        Assert.Contains(KnownHosts.Fingerprint(key), msg, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_dir, "kh"))); // not learned
    }

    [Fact]
    public void LearnedKeyLogsOnceThenNothing()
    {
        var log = new ListLogger<SshNetRunner>();
        var r = new SshNetRunner(new SshConfig { User = "u", StrictHostKey = "accept-new" }, "127.0.0.1", log);
        byte[] key = [1, 2, 3];
        r.CheckHostKey(Path.Combine(_dir, "kh"), "ssh-ed25519", key);
        var (level, msg) = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Information, level);
        Assert.Contains(KnownHosts.Fingerprint(key), msg, StringComparison.Ordinal);
        r.CheckHostKey(Path.Combine(_dir, "kh"), "ssh-ed25519", key);
        Assert.Single(log.Entries); // known now, quiet
    }
}
