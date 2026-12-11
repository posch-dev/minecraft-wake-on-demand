using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public sealed class DatapackNameTests
{
    [Theory]
    [InlineData("https://example.com/packs/pack.zip", "pack.zip")]
    [InlineData("https://example.com/packs/My%20Pack%20(2).zip?download=1", "My Pack (2).zip")]
    [InlineData("https://example.com/download/", null)]
    [InlineData("https://example.com/download?id=5", null)]
    [InlineData("https://example.com/PACK.ZIP", null)]
    [InlineData("https://example.com/.zip", null)]
    [InlineData("ftp://example.com/pack.zip", null)]
    [InlineData("not a link", null)]
    public void NameComesFromTheLink(string url, string? name) => Assert.Equal(name, DatapackName.FromUrl(url));
}
