using McWod.Core;

namespace McWod.Core.Tests;

/// <summary>tmp + rename and the file rights.</summary>
public sealed class OwnerOnlyFileTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-oof").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void ReplaceKeepsNoTmpAndOverwrites()
    {
        var file = Path.Combine(_dir, "a.json");

        OwnerOnlyFile.Replace(file, "one", durable: true);
        OwnerOnlyFile.Replace(file, "two");

        Assert.Equal("two", File.ReadAllText(file));
        Assert.Equal([file], Directory.GetFiles(_dir));
    }

    [Fact]
    public void SharedFilesKeepTheDefaultRights()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var own = Path.Combine(_dir, "own");
        var shared = Path.Combine(_dir, "shared");

        OwnerOnlyFile.Replace(own, "x");
        OwnerOnlyFile.Replace(shared, "x", shared: true);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(own));
        Assert.True(File.GetUnixFileMode(shared).HasFlag(UnixFileMode.GroupRead) || File.GetUnixFileMode(shared).HasFlag(UnixFileMode.OtherRead));
    }
}
