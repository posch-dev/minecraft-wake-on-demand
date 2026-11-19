using McWod.Core;

namespace McWod.Core.Tests;

public sealed class WorldNameTests
{
    [Theory]
    [InlineData("world")]
    [InlineData("Gronkh_Survival")]
    [InlineData("9-lives")]
    [InlineData("abcdefghijklmnopqrstuvwxyz012345")]
    public void ValidNames(string name) => Assert.True(WorldName.IsValid(name));

    [Theory]
    [InlineData("")]
    [InlineData("-world")]
    [InlineData("_world")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    [InlineData("has space")]
    [InlineData("../world")]
    [InlineData("world\n")]
    public void InvalidNames(string name) => Assert.False(WorldName.IsValid(name));

    [Fact]
    public void UnderscoresAreShownAsSpaces() => Assert.Equal("My World-2", WorldName.Shown("My_World-2"));
}
