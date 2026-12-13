using McWod.App.Control;
using McWod.App.Look;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves the symbols of the worlds: the items, their pictures from the cache and setting another symbol for a world.
/// </summary>
internal static class WorldItemsApi
{
    /// <summary>
    /// Adds /api/worlds/items, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application to map the routes on, before the fallback.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="textures">The cache of item pictures.</param>
    /// <param name="dataDir">The data directory.</param>
    public static void Map(WebApplication app, ControlHandler handle, ItemPictures textures, string dataDir)
    {
        app.MapGet("/api/worlds/items", c => ViewAsync(c, handle, textures, dataDir));
        app.MapGet("/api/worlds/items/{id}", c => PictureAsync(c, textures));
        app.MapPost("/api/worlds/item", c => ChooseAsync(c, handle));
    }

    // the first look starts the download, the world_items event tells when it is done
    private static async Task ViewAsync(HttpContext c, ControlHandler handle, ItemPictures textures, string dataDir)
    {
        textures.LoadMissing();
        WorldItemView[] items = [.. ItemPictures.Usable(dataDir).Select(i => new WorldItemView(i.Id, i.Label, i.Group, i.Family, textures.Find(i.Id) is not null))];
        var taken = (await handle("worlds", [], c.RequestAborted).ConfigureAwait(false) as WorldsReply)?.Worlds.Select(w => w.Item).ToHashSet() ?? [];
        var free = items.Where(i => !taken.Contains(i.Id)).ToArray();
        var suggest = free.Length > 0 ? free[Random.Shared.Next(free.Length)].Id : null;
        await Respond.Json(c, new WorldItemsView(textures.Find(ItemPictures.Logo) is not null, items, suggest), WebJsonContext.Default.WorldItemsView).ConfigureAwait(false);
    }

    private static async Task PictureAsync(HttpContext c, ItemPictures textures)
    {
        if (textures.Find((string)c.Request.RouteValues["id"]!) is not { } file)
        {
            await Respond.Text(c, StatusCodes.Status404NotFound, "No picture.").ConfigureAwait(false);
            return;
        }

        await Respond.Png(c, file, "private, max-age=86400").ConfigureAwait(false);
    }

    private static async Task ChooseAsync(HttpContext c, ControlHandler handle)
    {
        if (await Respond.Body(c, WebJsonContext.Default.WorldItemRequest).ConfigureAwait(false) is { } body)
        {
            await WorldsApi.RunAsync(c, handle, "world-item", body.Name, body.Item).ConfigureAwait(false);
        }
    }
}
