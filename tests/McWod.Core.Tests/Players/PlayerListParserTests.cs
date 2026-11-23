using McWod.Players;

namespace McWod.Core.Tests.Players;

public sealed class PlayerListParserTests
{
    [Theory]
    [InlineData("There are 2 of a max of 20 players online: Gronkh, Notch", "Gronkh,Notch")]
    [InlineData("There are 0 of a max of 20 players online: ", "")]
    [InlineData("There are 0 of a max of 20 players online:", "")]
    [InlineData("There are 2/20 players online:\nGronkh, Notch", "Gronkh,Notch")]
    [InlineData("There are 1/20 players online:\r\nGronkh\r\n", "Gronkh")]
    [InlineData("There are 0/20 players online:\n", "")]
    [InlineData("§6There are §c1§6 of a max of §c20§6 players online: §fGronkh", "Gronkh")]
    [InlineData("noise\nThere are 1 of a max of 5 players online: DrDonut", "DrDonut")]
    public void ParsesVersions(string reply, string expected)
    {
        var names = PlayerListParser.Parse(reply);
        Assert.NotNull(names);
        Assert.Equal(expected, string.Join(',', names));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Unknown command")]
    public void UnknownIsNull(string reply) => Assert.Null(PlayerListParser.Parse(reply));
}
