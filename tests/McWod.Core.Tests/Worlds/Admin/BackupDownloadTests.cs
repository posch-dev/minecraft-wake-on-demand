using McWod.Core;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class BackupDownloadTests
{
    [Theory]
    [InlineData(true, "server-20260101-120000.tar.gz", "backup-download auto server-20260101-120000.tar.gz")]
    [InlineData(false, "Notchland-20260101-120000.tar.gz", "backup-download world Notchland-20260101-120000.tar.gz")]
    public async Task CopiesTheArchiveIntoTheStream(bool auto, string file, string sent)
    {
        var fake = new FakeSshRunner { Download = [1, 2, 3] };
        using var output = new MemoryStream();

        await new ServerAdmin(fake, new FakeBackend()).Backups.DownloadAsync(auto, file, output);

        Assert.Equal([sent], fake.Sent);
        Assert.Equal([1, 2, 3], output.ToArray());
    }

    [Theory]
    [InlineData(true, "../server-20260101-120000.tar.gz")]
    [InlineData(true, "server-20260101-120000.tar.zst")]
    [InlineData(true, "server-20260101-120000.tar.gz\n")]
    [InlineData(false, "Notchland-20260101-120000.tar.zst")]
    [InlineData(false, "Notchland-20260101-120000.tar.gz x")]
    public async Task OddNamesNeverReachTheWrapper(bool auto, string file)
    {
        var fake = new FakeSshRunner();

        await Assert.ThrowsAsync<BackendException>(() => new ServerAdmin(fake, new FakeBackend()).Backups.DownloadAsync(auto, file, Stream.Null));
        Assert.Empty(fake.Sent);
    }

    [Fact]
    public async Task WrapperRefusalIsTheError()
    {
        var fake = new FakeSshRunner("mcwod: no backup server-20260101-120000.tar.gz", 1);

        var e = await Assert.ThrowsAsync<BackendException>(() => new ServerAdmin(fake, new FakeBackend()).Backups.DownloadAsync(true, "server-20260101-120000.tar.gz", Stream.Null));
        Assert.Equal("no backup server-20260101-120000.tar.gz", e.Message);
    }
}
