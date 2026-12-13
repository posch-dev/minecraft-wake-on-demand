using McWod.App.Invite;
using McWod.Core.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves the invite page with the addresses to hand out, behind the login gate like every /api path.
/// </summary>
internal static class InviteApi
{
    /// <summary>
    /// Adds GET /api/invite.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="watcher">The watcher section of the config, providing the listen port.</param>
    /// <param name="duck">The DuckDNS section of the config.</param>
    public static void Map(WebApplication app, WatcherConfig watcher, DuckDnsConfig duck)
    {
        var publicIp = new PublicIp(new HttpClient(), TimeProvider.System);
        app.MapGet("/api/invite", async c => await Respond.Json(c, (await InviteAddresses.ForAsync(watcher, duck, LanAddress.Find(), publicIp, c.RequestAborted)).ToArray(), WebJsonContext.Default.InviteAddressArray));
    }
}
