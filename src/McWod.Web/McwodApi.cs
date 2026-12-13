using McWod.App.Control;
using McWod.App.Settings;
using McWod.Core.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves the McWOD settings page: the config.yml form, the check of edits and the save, with the rules taken from <see cref="McwodForm"/>. The running McWOD reloads the file itself.
/// </summary>
internal static class McwodApi
{
    /// <summary>
    /// Adds /api/mcwod, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="path">The path of config.yml.</param>
    /// <param name="handle">The handler that runs control commands.</param>
    /// <param name="dashboard">The dashboard service, poked after a save so the dashboard shows the new config.</param>
    /// <param name="started">The start time of this McWOD, so that what was saved later can wait for a restart.</param>
    public static void Map(WebApplication app, string path, ControlHandler handle, DashboardService dashboard, DateTimeOffset started)
    {
        app.MapGet("/api/mcwod", c => ViewAsync(c, path, handle, started));
        app.MapPost("/api/mcwod/check", async c =>
        {
            if (await FormAsync(c, path) is var (form, _))
            {
                await Respond.Json(c, form.Check(), WebJsonContext.Default.FormCheck).ConfigureAwait(false);
            }
        });
        app.MapPost("/api/mcwod/save", c => SaveAsync(c, path, handle, dashboard));
    }

    private static async Task ViewAsync(HttpContext c, string path, ControlHandler handle, DateTimeOffset started)
    {
        McwodForm form;
        try
        {
            form = new McwodForm(ConfigLoader.LoadFile(path));
        }
        catch (ConfigException e)
        {
            await Respond.Json(c, new ServerView(false, e.Message, string.Empty, false, [], []), WebJsonContext.Default.ServerView).ConfigureAwait(false);
            return;
        }

        // Running = a restart of McWOD can be offered
        var status = await handle("status", [], c.RequestAborted).ConfigureAwait(false) as StatusReply;
        var fields = SettingsHistory.WithWaiting(path, form, started);
        await Respond.Json(c, new ServerView(true, null, string.Empty, status is { Ok: true } && Locks.Supervised(status) is null, [.. form.Groups], fields), WebJsonContext.Default.ServerView).ConfigureAwait(false);
    }

    private static async Task SaveAsync(HttpContext c, string path, ControlHandler handle, DashboardService dashboard)
    {
        if (await FormAsync(c, path) is not var (form, restart) || await ServerApi.RefusedAsync(c, form).ConfigureAwait(false))
        {
            return;
        }

        ConfigFile.Update(path, form.Write);
        SettingsHistory.Record(path, form);
        dashboard.PokeAfterReload();

        if (restart && form.Check().Changes.Length > 0 && await handle("restart-mcwod", [], c.RequestAborted).ConfigureAwait(false) is { Ok: false } bad)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, "Saved, but the restart failed: " + bad.Error).ConfigureAwait(false);
            return;
        }

        c.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    // body + the file as it is now with the edits in; writes the error reply itself and returns null
    private static async Task<(McwodForm Form, bool Restart)?> FormAsync(HttpContext c, string path)
    {
        if (await Respond.Body(c, WebJsonContext.Default.FormSave).ConfigureAwait(false) is not { } body)
        {
            return null;
        }

        var form = new McwodForm(ConfigLoader.LoadFile(path));

        form.Apply(body.Values, body.Loaded);
        return (form, body.Restart);
    }
}
