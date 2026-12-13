using System.Text.Json;
using McWod.App.Control;
using McWod.App.Dashboard;
using McWod.App.Settings;
using McWod.App.Worlds;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Dashboard;
using McWod.Worlds.Admin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace McWod.Web;

/// <summary>
/// Serves the backups page: the form (rules from <see cref="BackupForm"/>), status and list, and restore.
/// </summary>
internal static class BackupsApi
{
    private const string Asleep = "The server PC is asleep, wake it to see the backups.";

    /// <summary>
    /// Adds /api/backups, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="dashboard">The dashboard service, used to publish the restore end on the live stream.</param>
    /// <param name="handle">The handler that runs control commands.</param>
    /// <param name="configPath">The path of config.yml, used for wait-for-backup.</param>
    /// <param name="time">The clock used for the status lines.</param>
    /// <param name="download">The delegate of ServerAdmin.Backups.DownloadAsync, taking the auto flag, the file name, the output stream and a cancellation token.</param>
    public static void Map(WebApplication app, DashboardService dashboard, ControlHandler handle, string configPath, TimeProvider time, Func<bool, string, Stream, CancellationToken, Task> download)
    {
        app.MapGet("/api/backups", c => ViewAsync(c, handle, configPath));
        app.MapPost("/api/backups/check", async c =>
        {
            if (await FormAsync(c, handle, configPath).ConfigureAwait(false) is { } form)
            {
                await Respond.Json(c, form.Check(), WebJsonContext.Default.FormCheck).ConfigureAwait(false);
            }
        });
        app.MapPost("/api/backups/save", c => SaveAsync(c, handle, configPath));
        app.MapGet("/api/backups/list", c => ListAsync(c, handle, time));
        app.MapPost("/api/backups/restore", c => RestoreAsync(c, dashboard, handle));
        app.MapGet("/api/backups/download", c => DownloadAsync(c, handle, download));
    }

    /// <summary>
    /// Reads the wrapper settings and config.yml once.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="handle">The handler that runs control commands.</param>
    /// <param name="configPath">The path of config.yml.</param>
    /// <returns>
    /// The backup form, or the error text when the settings are not ready.
    /// </returns>
    internal static async Task<(BackupForm? Form, string? Error)> LoadAsync(HttpContext c, ControlHandler handle, string configPath)
    {
        if ((await PcAsync(c, handle).ConfigureAwait(false)).Asleep is not null)
        {
            return (null, Asleep);
        }

        var r = await handle("backups", [], c.RequestAborted).ConfigureAwait(false);
        if (r is not BackupsReply { Settings: { } settings })
        {
            return (null, "Could not read the backups: " + (r.Error ?? "failed"));
        }

        try
        {
            return (new BackupForm(settings, ConfigLoader.LoadFile(configPath).Servers[0].Sleep), null);
        }
        catch (ConfigException e)
        {
            return (null, e.Message);
        }
    }

    // a suspended PC does not answer ssh, so nothing is asked then (no 30 s connect wait)
    private static async Task<(StatusReply? Status, string? Asleep)> PcAsync(HttpContext c, ControlHandler handle)
    {
        var status = await WorldsApi.StatusAsync(c, handle, "pc").ConfigureAwait(false);
        return (status, Locks.PcAwake(status));
    }

    private static async Task ViewAsync(HttpContext c, ControlHandler handle, string configPath)
    {
        var (form, error) = await LoadAsync(c, handle, configPath).ConfigureAwait(false);
        var view = form is null ? new ServerView(false, error, string.Empty, false, [], []) : new ServerView(true, null, string.Empty, false, [.. form.Groups], [.. form.Fields]);
        await Respond.Json(c, view, WebJsonContext.Default.ServerView).ConfigureAwait(false);
    }

    // wrapper rows one by one, the first failure stops it; config.yml after them
    private static async Task SaveAsync(HttpContext c, ControlHandler handle, string configPath)
    {
        if (await FormAsync(c, handle, configPath).ConfigureAwait(false) is not { } form || await ServerApi.RefusedAsync(c, form).ConfigureAwait(false))
        {
            return;
        }

        List<(ISettingValue[] Settings, Func<Task<string?>> Write)> steps = [.. form.Pending().Select(p => (p.Settings, ServerApi.Send(c, handle, p.Words)))];
        if (form.WaitForBackup.Changed)
        {
            steps.Add(([form.WaitForBackup], () => Task.FromResult(SaveWait(configPath, form.WaitForBackup.Value))));
        }

        if (await ServerApi.WriteAsync(c, configPath, form, steps).ConfigureAwait(false) is not null)
        {
            c.Response.StatusCode = StatusCodes.Status204NoContent;
        }
    }

    private static string? SaveWait(string configPath, bool wait)
    {
        try
        {
            ConfigFile.Update(configPath, cfg => cfg.Servers[0].Sleep.WaitForBackup = wait);
            return null;
        }
        catch (ConfigException e)
        {
            return e.Message;
        }
    }

    // body + fresh form with the edits in; writes the error reply itself and returns null
    private static async Task<BackupForm?> FormAsync(HttpContext c, ControlHandler handle, string configPath)
    {
        if (await Respond.Body(c, WebJsonContext.Default.FormSave).ConfigureAwait(false) is not { } body)
        {
            return null;
        }

        var (form, error) = await LoadAsync(c, handle, configPath).ConfigureAwait(false);
        if (form is null)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, error!).ConfigureAwait(false);
            return null;
        }

        form.Apply(body.Values);
        return form;
    }

    private static async Task ListAsync(HttpContext c, ControlHandler handle, TimeProvider time)
    {
        var (status, asleep) = await PcAsync(c, handle).ConfigureAwait(false);
        if (asleep is not null)
        {
            await Respond.Json(c, new BackupsList([], [], [], [], new() { ["restore"] = asleep, ["download"] = asleep }, Asleep, true), WebJsonContext.Default.BackupsList).ConfigureAwait(false);
            return;
        }

        var auto = await handle("backups", [], c.RequestAborted).ConfigureAwait(false);
        var worlds = await handle("worlds", [], c.RequestAborted).ConfigureAwait(false);
        var autoList = auto as BackupsReply;
        var worldList = worlds as WorldsReply;
        var lines = autoList is null ? [] : BackupStatus.Lines(autoList.Backups, autoList.Problem, autoList.CheckedAt, autoList.CheckOk, time.GetUtcNow()).Select(l => new Line(l.Text, l.Tone));
        DateTimeOffset?[] lineAt = autoList is null ? [] : [autoList.CheckedAt, autoList.Backups.Length == 0 ? null : autoList.Backups.Max(b => b.Created)];
        var choices = WorldFacts.RestoreChoices(worldList?.Backups ?? [], autoList?.Backups ?? []);
        var locks = new Dictionary<string, string>();
        if ((Locks.StoppedAndIdle(status) ?? (choices.Count > 0 ? null : "no backup yet")) is { } why)
        {
            locks["restore"] = why;
        }

        var error = !auto.Ok ? "Could not read the backups: " + auto.Error : !worlds.Ok ? "Could not read the world backups: " + worlds.Error : null;
        await Respond.Json(c, new BackupsList([.. lines], lineAt, [.. choices], [.. (worldList?.Worlds ?? []).Select(w => w.Name)], locks, error, false), WebJsonContext.Default.BackupsList).ConfigureAwait(false);
    }

    // checks first, then it runs on here; the end goes out as restore_done on the live stream
    private static async Task RestoreAsync(HttpContext c, DashboardService dashboard, ControlHandler handle)
    {
        if (await Respond.Body(c, WebJsonContext.Default.RestoreRequest).ConfigureAwait(false) is not { } body)
        {
            return;
        }

        var (status, asleep) = await PcAsync(c, handle).ConfigureAwait(false);
        if (await WorldsApi.LockedAsync(c, asleep ?? Locks.StoppedAndIdle(status)).ConfigureAwait(false))
        {
            return;
        }

        var worlds = await handle("worlds", [], c.RequestAborted).ConfigureAwait(false) as WorldsReply;
        var auto = body.Auto ? await handle("backups", [], c.RequestAborted).ConfigureAwait(false) as BackupsReply : null;
        var choice = WorldFacts.RestoreChoices(worlds?.Backups ?? [], auto?.Backups ?? []).FirstOrDefault(x => x.Auto == body.Auto && x.Backup.File == body.File);

        var world = body.Auto ? (worlds?.Worlds ?? []).FirstOrDefault(w => w.Name == body.World)?.Name : choice?.Backup.World;
        if (choice is null || world is null)
        {
            await Respond.Text(c, StatusCodes.Status404NotFound, choice is null ? "No such backup." : "No such world.").ConfigureAwait(false);
            return;
        }

        // Core refuses right away (server starts, another restore), so that is still an answer to this click
        var run = handle(choice.Command, [world, choice.Backup.File], CancellationToken.None);
        if (run.IsCompletedSuccessfully && await run.ConfigureAwait(false) is { Ok: false } no)
        {
            await WorldsApi.LockedAsync(c, no.Error ?? "failed").ConfigureAwait(false);
            return;
        }

        _ = FollowAsync(run, dashboard, world, choice.Backup.File);
        c.Response.StatusCode = StatusCodes.Status202Accepted;
    }

    // pokes: the wake button locks and unlocks without waiting for the next poll
    private static async Task FollowAsync(Task<ControlResponse> run, DashboardService dashboard, string world, string file)
    {
        dashboard.Poke();
        var r = await run.ConfigureAwait(false);
        var done = new RestoreDone(r.Ok, r.Ok ? $"{WorldName.Shown(world)} is restored from {file}." : r.Error ?? "failed");
        dashboard.Live.Publish("restore_done", JsonSerializer.Serialize(done, WebJsonContext.Default.RestoreDone));
        dashboard.Poke();
    }

    // headers go out with the 1st bytes, so a refusal before that is still a clean 409; later only a cut connection
    private static async Task DownloadAsync(HttpContext c, ControlHandler handle, Func<bool, string, Stream, CancellationToken, Task> download)
    {
        var kind = c.Request.Query["kind"].ToString();
        var file = c.Request.Query["file"].ToString();
        if (kind is not ("auto" or "world"))
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, "Bad request.").ConfigureAwait(false);
            return;
        }

        if (await WorldsApi.LockedAsync(c, (await PcAsync(c, handle).ConfigureAwait(false)).Asleep).ConfigureAwait(false))
        {
            return;
        }

        c.Response.ContentType = "application/octet-stream";
        c.Response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileNameStar = file }.ToString();
        try
        {
            await download(kind == "auto", file, c.Response.Body, c.RequestAborted).ConfigureAwait(false);
        }
        catch (BackendException e) when (!c.Response.HasStarted)
        {
            c.Response.Clear();
            await Respond.Text(c, StatusCodes.Status409Conflict, e.Message).ConfigureAwait(false);
        }
        catch (BackendException)
        {
            c.Abort();
        }
    }
}
