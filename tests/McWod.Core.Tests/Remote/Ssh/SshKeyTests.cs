using System.Diagnostics;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Remote.Ssh;

public sealed class SshKeyTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-key").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void CreatesKeyOnceAndReusesIt()
    {
        var path = Path.Combine(_dir, "sub", "id");
        var a = SshKey.Ensure(path);
        Assert.StartsWith("ssh-ed25519 AAAA", a, StringComparison.Ordinal);
        Assert.EndsWith(" mcwod", a, StringComparison.Ordinal);
        Assert.Equal(a, SshKey.Ensure(path));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        }
    }

    [Fact]
    public void OpenKeyIsClosedBeforeUse()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var path = Path.Combine(_dir, "open");
        SshKey.Ensure(path);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        SshKey.Ensure(path);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
    }

    [Fact]
    public void TwoKeysDiffer() =>
        Assert.NotEqual(SshKey.Ensure(Path.Combine(_dir, "a")), SshKey.Ensure(Path.Combine(_dir, "b")));

    [Fact]
    public void OpenSshAgreesOnPublicKey()
    {
        if (!File.Exists("/usr/bin/ssh-keygen"))
        {
            return;
        }

        var path = Path.Combine(_dir, "id");
        var ours = SshKey.Ensure(path);
        using var p = Process.Start(new ProcessStartInfo("/usr/bin/ssh-keygen", ["-y", "-f", path]) { RedirectStandardOutput = true })!;
        var theirs = p.StandardOutput.ReadToEnd().Trim();
        p.WaitForExit();
        Assert.Equal(0, p.ExitCode);
        Assert.Equal(theirs, ours);
    }

    [Fact]
    public void GarbageFileFails()
    {
        var path = Path.Combine(_dir, "bad");
        File.WriteAllText(path, "nope");
        Assert.Throws<SshFailedException>(() => SshKey.Ensure(path));
    }
}
