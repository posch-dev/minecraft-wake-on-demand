using McWod.App.Settings;
using McWod.Core.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves the command palette index: the settings of the pages that can be read now plus the dashboard actions.
/// </summary>
internal static class PaletteApi
{
    /// <summary>
    /// Adds /api/palette, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="configPath">The path of config.yml.</param>
    /// <param name="handle">The handler that runs control commands.</param>
    public static void Map(WebApplication app, string configPath, ControlHandler handle) =>
        app.MapGet("/api/palette", c => ViewAsync(c, configPath, handle));

    private static async Task ViewAsync(HttpContext c, string configPath, ControlHandler handle)
    {
        // a page that cannot be read now (server never woke, PC asleep, broken file) just has no entries
        List<PaletteEntry> settings = [];
        if ((await ServerApi.LoadAsync(handle, null, c.RequestAborted).ConfigureAwait(false)).Form is { } server)
        {
            settings.AddRange(server.Palette("server"));
        }

        try
        {
            var saved = ConfigLoader.LoadFile(configPath);
            settings.AddRange(new LookForm(saved).Palette("look"));
            if ((await BackupsApi.LoadAsync(c, handle, configPath).ConfigureAwait(false)).Form is { } backups)
            {
                settings.AddRange(backups.Palette("backups"));
            }

            // wait-for-backup is edited on the Backups page only
            settings.AddRange(new McwodForm(saved).Palette("mcwod").Where(e => e.Id != "sleep-backup"));
        }
        catch (ConfigException)
        {
        }

        await Respond.Json(c, new PaletteView([.. settings], DashboardActions.Palette), WebJsonContext.Default.PaletteView).ConfigureAwait(false);
    }
}
