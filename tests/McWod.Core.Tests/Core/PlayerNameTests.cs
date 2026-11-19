using McWod.Core;

namespace McWod.Core.Tests;

public sealed class PlayerNameTests
{
    [Theory]
    [InlineData("Gronkh")]
    [InlineData("Chaosflo44")]
    [InlineData("GermanLetsPlay")]
    public void ValidNames(string name) => Assert.True(PlayerName.IsValid(name));

    [Theory]
    [InlineData("")]
    [InlineData("Seventeencharname")]
    [InlineData("has-dash")]
    [InlineData("has space")]
    [InlineData("Ä")]
    public void InvalidNames(string name) => Assert.False(PlayerName.IsValid(name));
}
