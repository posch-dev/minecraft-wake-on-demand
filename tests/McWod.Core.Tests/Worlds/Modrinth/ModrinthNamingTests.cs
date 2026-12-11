using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Modrinth;

public class ModrinthNamingTests
{
    [Theory]
    [InlineData("1.21.4", "1.21.4")]
    [InlineData("1.21.0", "1.21")]
    [InlineData("1.21", "1.21")]
    [InlineData("26.1", "26.1")]
    public void GameVersionsMatchModrinthNames(string v, string expected) => Assert.Equal(expected, ModrinthNaming.GameVersion(Version.Parse(v)));

    [Theory]
    [InlineData("Vein Miner v1.3.6.zip", "p", "Vein Miner v1.3.6.zip")]
    [InlineData("a/b\\c  d.zip", "p", "a_b_c d.zip")]
    [InlineData("..hidden.zip", "p", "hidden.zip")]
    [InlineData("pack.jar", "my-pack", "my-pack-1.0.zip")]
    [InlineData("packü.zip", "p", "pack_.zip")]
    public void FileNamesAreMadeSafe(string file, string slug, string expected) =>
        Assert.Equal(expected, ModrinthNaming.PackFileName(new() { FileName = file, Slug = slug, VersionNumber = "1.0" }));
}
