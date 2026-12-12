using McWod.Core;
using McWod.Minecraft.Server;

namespace McWod.Core.Tests.Power.Server;

/// <summary>learned version and its cache file.</summary>
public sealed class VersionCheckTests : ServerInstanceTestBase, IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-inst").FullName;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task VersionCachedToFileAndLoaded()
    {
        var path = Path.Combine(_dir, "version.json");
        Net.Status = V1214;
        await Make(path).RefreshAsync();
        Assert.Equal(V1214, Make(path).Version);
    }

    [Fact]
    public async Task EmptyVersionNotLearned()
    {
        Net.Status = new ServerVersion(string.Empty, 0);
        var s = Make();
        Assert.Equal(ServerState.Online, await s.RefreshAsync()); // still counts as up
        Assert.Null(s.Version);
    }

    [Fact]
    public async Task CorruptOrMissingCacheIgnored()
    {
        Assert.Null(Make(Path.Combine(_dir, "none.json")).Version);
        var path = Path.Combine(_dir, "bad.json");
        await File.WriteAllTextAsync(path, "not json");
        Assert.Null(Make(path).Version);
    }
}
