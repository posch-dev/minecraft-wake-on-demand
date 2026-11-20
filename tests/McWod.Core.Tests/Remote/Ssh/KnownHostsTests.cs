using System.Security.Cryptography;
using System.Text;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Remote.Ssh;

public sealed class KnownHostsTests : IDisposable
{
    private static readonly byte[] KeyA = [1, 2, 3, 4];
    private static readonly byte[] KeyB = [9, 9, 9, 9];
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-kh").FullName;

    private string File_ => Path.Combine(_dir, "sub", "known_hosts");

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void AcceptNewLearnsThenMatches()
    {
        KnownHosts.Verify(File_, "accept-new", "192.168.1.50", 22, "ssh-ed25519", KeyA);
        Assert.Contains("192.168.1.50 ssh-ed25519 ", File.ReadAllText(File_), StringComparison.Ordinal);
        KnownHosts.Verify(File_, "yes", "192.168.1.50", 22, "ssh-ed25519", KeyA);
    }

    [Fact]
    public void ChangedKeyFailsEvenWithAcceptNew()
    {
        KnownHosts.Verify(File_, "accept-new", "192.168.1.50", 22, "ssh-ed25519", KeyA);
        var e = Assert.Throws<SshFailedException>(() => KnownHosts.Verify(File_, "accept-new", "192.168.1.50", 22, "ssh-ed25519", KeyB));
        Assert.Contains("changed", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownKeyFailsInYesMode()
    {
        Assert.Throws<SshFailedException>(() => KnownHosts.Verify(File_, "yes", "192.168.1.50", 22, "ssh-ed25519", KeyA));
        Assert.False(File.Exists(File_));
    }

    [Fact]
    public void NoModeAcceptsAnythingAndWritesNothing()
    {
        KnownHosts.Verify(File_, "no", "192.168.1.50", 22, "ssh-ed25519", KeyA);
        Assert.False(File.Exists(File_));
    }

    [Fact]
    public void AskLearnsOnlyWhenConfirmed()
    {
        string? seen = null;
        Assert.Throws<SshFailedException>(() => KnownHosts.Verify(File_, "ask", "192.168.1.50", 22, "ssh-ed25519", KeyA, (_, fp) =>
            {
                seen = fp;
                return false;
            }));
        Assert.Equal(KnownHosts.Fingerprint(KeyA), seen);
        Assert.False(File.Exists(File_));
        Assert.Throws<SshFailedException>(() => KnownHosts.Verify(File_, "ask", "192.168.1.50", 22, "ssh-ed25519", KeyA)); // no callback = no
        Assert.True(KnownHosts.Verify(File_, "ask", "192.168.1.50", 22, "ssh-ed25519", KeyA, (_, _) => true));
        Assert.False(KnownHosts.Verify(File_, "ask", "192.168.1.50", 22, "ssh-ed25519", KeyA, (_, _) => throw new InvalidOperationException("known key must not ask")));
    }

    [Fact]
    public void AskNeverAcceptsChangedKey()
    {
        KnownHosts.Verify(File_, "accept-new", "192.168.1.50", 22, "ssh-ed25519", KeyA);
        Assert.Throws<SshFailedException>(() => KnownHosts.Verify(File_, "ask", "192.168.1.50", 22, "ssh-ed25519", KeyB, (_, _) => true));
    }

    [Fact]
    public void OtherPortIsOtherHost()
    {
        KnownHosts.Verify(File_, "accept-new", "192.168.1.50", 2222, "ssh-ed25519", KeyA);
        Assert.Contains("[192.168.1.50]:2222 ", File.ReadAllText(File_), StringComparison.Ordinal);
        Assert.Throws<SshFailedException>(() => KnownHosts.Verify(File_, "yes", "192.168.1.50", 22, "ssh-ed25519", KeyA));
    }

    [Fact]
    public void HashedEntryMatches()
    {
        var salt = new byte[] { 5, 6, 7, 8 };
#pragma warning disable CA5350
        var hash = HMACSHA1.HashData(salt, Encoding.UTF8.GetBytes("192.168.1.50"));
#pragma warning restore CA5350
        Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
        File.WriteAllText(File_, $"# c\n|1|{Convert.ToBase64String(salt)}|{Convert.ToBase64String(hash)} ssh-ed25519 {Convert.ToBase64String(KeyA)}\n");
        KnownHosts.Verify(File_, "yes", "192.168.1.50", 22, "ssh-ed25519", KeyA);
        Assert.Throws<SshFailedException>(() => KnownHosts.Verify(File_, "yes", "192.168.1.50", 22, "ssh-ed25519", KeyB));
    }

    [Fact]
    public void FingerprintFormat() => Assert.StartsWith("SHA256:", KnownHosts.Fingerprint(KeyA), StringComparison.Ordinal);
}
