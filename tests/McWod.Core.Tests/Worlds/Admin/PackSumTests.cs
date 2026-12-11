using McWod.Core;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class PackSumTests
{
    [Theory]
    [InlineData("ftp://example.invalid/pack.zip")]
    [InlineData("file:///pack.zip")]
    [InlineData("not a link")]
    public async Task OnlyHttpLinksAreLoaded(string url) =>
        await Assert.ThrowsAsync<BackendException>(() => PackSum.OfAsync(url, default));
}
