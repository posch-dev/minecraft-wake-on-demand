using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class WorldListTests
{
    [Fact]
    public void Worlds()
    {
        var w = WorldList.Parse("world a 100 1700000000\nworld b 2 1700000001 *\nbackup a-20260102-120000.tar.gz 5 1700000500\nbackup a-20260101-120000.tar.gz 5 1700000100\ngarbage\n");
        Assert.Equal(["a", "b"], w.Worlds.Select(x => x.Name));
        Assert.True(w.Worlds[1].Selected);
        Assert.False(w.Worlds[0].Selected);
        Assert.Equal(102400, w.Worlds[0].SizeBytes);
        Assert.Equal("a-20260101-120000.tar.gz", w.Backups[0].File);
        Assert.Equal("a", w.Backups[0].World);
    }

    [Theory]
    [InlineData("world worlds/main 4 1700000000 *\n", true)]
    [InlineData("world My World 4 1700000000 *\n", true)]
    [InlineData("world My 5 4 1700000000 *\n", true)]
    [InlineData("backup a-20260102-120000.tar.gz 5 1700000500\n", false)]
    public void OddWorldNamesCountButAreNotListed(string text, bool has)
    {
        var w = WorldList.Parse(text);
        Assert.Equal(has, w.HasWorld);
        Assert.Empty(w.Worlds);
    }

    [Fact]
    public void ParseWorldsMarksNew()
    {
        var w = WorldList.Parse("world a 100 1700000000\nworld Gronkh 0 0 * new\n").Worlds;
        Assert.False(w[0].IsNew);
        Assert.True(w[1].IsNew && w[1].Selected);
    }
}
