using System.Net;
using McWod.Look.Items;

namespace McWod.Web.Tests;

/// <summary>symbols of the worlds, the cache is filled by hand so nothing is loaded.</summary>
public sealed partial class WebHostTests
{
    [Fact]
    public async Task ItemsAndPicturesComeFromTheCache()
    {
        var cache = Directory.CreateDirectory(Path.Combine(dir, "world-items")).FullName;
        await File.WriteAllTextAsync(Path.Combine(cache, "loaded.txt"), string.Join('\n', ItemCatalog.All.Select(i => i.Id)));
        await File.WriteAllBytesAsync(Path.Combine(cache, "cake.png"), [1, 2, 3]);
        using var stranger = await http.GetAsync(new Uri("/api/worlds/items/cake", UriKind.Relative));
        await LoginAsync();

        var view = await http.GetStringAsync(new Uri("/api/worlds/items", UriKind.Relative));
        using var cake = await http.GetAsync(new Uri("/api/worlds/items/cake", UriKind.Relative));
        using var config = await http.GetAsync(new Uri("/api/worlds/items/..%2Fconfig", UriKind.Relative));

        Assert.Equal("""{"logo":false,"items":[{"id":"cake","label":"Cake","group":"Food","texture":true}],"suggest":"cake"}""", view);
        Assert.Equal([1, 2, 3], await cake.Content.ReadAsByteArrayAsync());
        Assert.Equal("image/png", cake.Content.Headers.ContentType?.MediaType);
        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.NotFound], [stranger.StatusCode, config.StatusCode]);
    }

    [Fact]
    public async Task AnotherItemGoesThroughTheControlHandler()
    {
        var csrf = await LoginAsync();
        using var ok = await PostAsync("/api/worlds/item", new { name = "Dner", item = "cake" }, csrf);
        failing = "world-item";
        using var taken = await PostAsync("/api/worlds/item", new { name = "Dner", item = "bow" }, csrf);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], [ok.StatusCode, taken.StatusCode]);
        Assert.Contains("world-item Dner cake", sent);
    }
}
