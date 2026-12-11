using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public sealed class NewWorldTests
{
    [Theory]
    [InlineData("Gronkh", "", null)]
    [InlineData("Notch_2", "-42", null)]
    [InlineData("Dner", "Paluten", null)]
    [InlineData("", "", "Name")]
    [InlineData("_x", "", "Name")]
    [InlineData("a b", "", "Name")]
    [InlineData("Zombey", "has space", "Seed")]
    [InlineData("Zombey", "--1", "Seed")]
    [InlineData("Kedos", "", "exists")]
    public void CheckMatchesWrapperRules(string name, string seed, string? error)
    {
        var r = NewWorld.Check(name, seed, ["Kedos"]);
        if (error is null)
        {
            Assert.Null(r);
        }
        else
        {
            Assert.Contains(error, r, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void CallsSetPropsBeforeCreate()
    {
        var c = NewWorld.Calls("Stegi", "7", "flat", false, false);
        Assert.Equal("props-set", c[0].Cmd);
        Assert.Equal(["level-type", "flat"], c[0].Args);
        Assert.Equal(["generate-structures", "false"], c[1].Args);
        Assert.Equal("world-create", c[2].Cmd);
        Assert.Equal(["Stegi", "7"], c[2].Args);
        Assert.Equal(["Stegi"], NewWorld.Calls("Stegi", string.Empty, "normal", true, false)[2].Args);
        Assert.Equal(["Stegi", "hardcore=true"], NewWorld.Calls("Stegi", string.Empty, "normal", true, true)[2].Args);
        Assert.Equal(["Stegi", "item=cake"], NewWorld.Calls("Stegi", string.Empty, "normal", true, false, "cake")[2].Args);
    }

    [Fact]
    public void SplitItemTakesTheItemWordOff()
    {
        var (rest, item) = NewWorld.SplitItem(["Stegi", "7", "hardcore=true", "item=cake"]);
        Assert.Equal(("Stegi 7 hardcore=true", "cake"), (string.Join(' ', rest), item));
        Assert.Null(NewWorld.SplitItem(["Stegi"]).Item);
    }
}
