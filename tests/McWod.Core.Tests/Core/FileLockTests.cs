using McWod.Core;

namespace McWod.Core.Tests;

public sealed class FileLockTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-fl").FullName;

    private string Cfg => Path.Combine(_dir, "config.yml");

    private string LockFile => Path.Combine(_dir, ".config-lock");

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void WaitEndsWithAClearMessageAndTheNextOneGetsIt()
    {
        using (FileLock.Take(Cfg))
        {
            var e = Assert.Throws<IOException>(() => FileLock.Take(Cfg, TimeSpan.FromMilliseconds(60)));
            Assert.Contains("another save is still running", e.Message, StringComparison.Ordinal);
        }

        FileLock.Take(Cfg, TimeSpan.Zero).Dispose();
    }

    [Fact]
    public void MissingFolderFailsAtOnce() =>
        Assert.Throws<DirectoryNotFoundException>(() => FileLock.Take(Path.Combine(_dir, "none", "config.yml")));

    // read-only is what the service user has on a file made by root
    [Fact]
    public void EveryUserCanTakeIt()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        FileLock.Take(Cfg).Dispose();
        Assert.True(File.GetUnixFileMode(LockFile).HasFlag(UnixFileMode.OtherRead));

        File.SetUnixFileMode(LockFile, UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        using var only = FileLock.Take(Cfg, TimeSpan.Zero);
        Assert.Throws<IOException>(() => FileLock.Take(Cfg, TimeSpan.Zero));
    }
}
