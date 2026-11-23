using McWod.Players;

namespace McWod.Core.Tests.Players;

public class LocatorColorTests
{
    // vectors from the 26.2 client, brightness 0.9 on the low 24 bits of the UUID hash
    [Theory]
    [InlineData("069a79f4-44e9-4726-a5be-fca90e38aaf5", "#e66185")]
    [InlineData("853c80ef-3c37-49fd-aa49-938b674adae6", "#0ee6e4")]
    [InlineData("61699b2e-d327-4a01-9f1e-0ea8c3f06bc6", "#cce653")]
    [InlineData("c06f8906-4c8a-4911-9c29-ea1dbd1aab82", "#e68a92")]
    [InlineData("6ab43178-89fd-4905-97f6-0f67d9d76fd9", "#7a1ce6")]
    public void ColourComesFromTheUuid(string uuid, string expected) => Assert.Equal(expected, LocatorColor.FromUuid(uuid));

    [Fact]
    public void NoUuidNoColour()
    {
        Assert.Null(LocatorColor.FromUuid(null));
        Assert.Null(LocatorColor.FromUuid("Gronkh"));
    }

    [Theory]
    [InlineData("1.21.5", false)]
    [InlineData("1.20.4", false)]
    [InlineData("1.21.6", true)]
    [InlineData("1.21.10", true)]
    [InlineData("26.1", true)]
    [InlineData("25w17a", true)]
    [InlineData(null, true)]
    public void SupportedFrom1216(string? version, bool expected) => Assert.Equal(expected, LocatorColor.Supported(version));

    [Fact]
    public void SetColourIsTheLow24Bits() => Assert.Equal("#ff0000", LocatorColor.FromRgb(unchecked((int)0xFFFF0000)));
}
