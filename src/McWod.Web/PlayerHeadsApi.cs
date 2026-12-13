using McWod.App.Players;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace McWod.Web;

/// <summary>
/// Serves player heads as png images from the cache next to config.yml.
/// </summary>
internal static class PlayerHeadsApi
{
    private const int LargestAnswer = 1024 * 1024;

    /// <summary>
    /// Adds /api/heads, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="configPath">The path of config.yml; its folder is the data directory.</param>
    /// <param name="time">The clock.</param>
    public static void Map(WebApplication app, string configPath, TimeProvider time)
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = LargestAnswer };
        var heads = new PlayerHeadFiles(http, configPath, time, app.Logger);
        app.MapGet("/api/heads/{uuid}", c => HeadAsync(c, heads));
    }

    // 404 = the page shows the colour
    private static async Task HeadAsync(HttpContext c, PlayerHeadFiles heads)
    {
        if (await heads.FileAsync((string?)c.Request.RouteValues["uuid"], c.RequestAborted).ConfigureAwait(false) is not { } file)
        {
            c.Response.Headers.CacheControl = "no-store";
            await Respond.Text(c, StatusCodes.Status404NotFound, "No head.").ConfigureAwait(false);
            return;
        }

        await Respond.Png(c, file, "private, max-age=3600").ConfigureAwait(false);
    }
}
