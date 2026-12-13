using System.Globalization;
using System.Text;
using System.Text.Json;
using McWod.App.Control;
using McWod.App.Dashboard;
using McWod.App.Export;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Core.History;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves log and console as a text download; the text itself comes from <see cref="LogExport"/>.
/// </summary>
internal static class ExportApi
{
    // same cap as the events call
    private const string Everything = "5000";

    /// <summary>
    /// Adds /api/log/export and /api/console/export, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="configPath">The path of the config file, used for the export header.</param>
    /// <param name="handle">The handler that runs control commands.</param>
    /// <param name="version">The McWOD version.</param>
    /// <param name="time">The clock.</param>
    public static void Map(WebApplication app, string configPath, ControlHandler handle, string version, TimeProvider time)
    {
        app.MapGet("/api/log/export", c => LogAsync(c, configPath, handle, version, time));
        app.MapPost("/api/console/export", c => ConsoleAsync(c, configPath, handle, version, time));
    }

    private static async Task LogAsync(HttpContext c, string configPath, ControlHandler handle, string version, TimeProvider time)
    {
        var q = c.Request.Query;
        var all = q["scope"] == "all";
        var filter = q["filter"].ToString() is { Length: > 0 } f ? f : "all";
        var level = q["level"].ToString() is { Length: > 0 } l ? l : "info";
        var source = q["source"].ToString() is { Length: > 0 } s ? s : "all";
        if (!LogModel.Filters.Contains(filter) || !LogEvents.Levels.Contains(level) || !EventOrigin.Sources.Contains(source) || !Time(q["from"].ToString(), out var from) || !Time(q["to"].ToString(), out var to))
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, "Bad filter, level, source or time.").ConfigureAwait(false);
            return;
        }

        var reply = await handle("events", [Everything], c.RequestAborted).ConfigureAwait(false);
        if (!reply.Ok)
        {
            await Respond.Text(c, StatusCodes.Status502BadGateway, reply.Error ?? "failed").ConfigureAwait(false);
            return;
        }

        var model = new LogModel();
        model.Load((reply as EventsReply)?.Events ?? []);
        var search = q["search"].ToString().Trim();
        var entries = all ? model.Entries : model.Selected(filter, search, level, source, from, to);
        var head = q["settings"] == "0" ? null : await HeadAsync(c, configPath, handle, version, time, LogExport.ViewText(all, filter, level, search, source, from, to)).ConfigureAwait(false);
        await SendAsync(c, "log", LogExport.Log(entries, head), time).ConfigureAwait(false);
    }

    // empty = no limit, else ISO 8601
    private static bool Time(string text, out DateTimeOffset? time)
    {
        time = null;
        if (text.Length == 0)
        {
            return true;
        }

        var ok = DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t);
        time = ok ? t : null;
        return ok;
    }

    private static async Task ConsoleAsync(HttpContext c, string configPath, ControlHandler handle, string version, TimeProvider time)
    {
        if (await Respond.Body(c, WebJsonContext.Default.ConsoleExportRequest).ConfigureAwait(false) is not { } body)
        {
            return;
        }

        var head = body.Settings ? await HeadAsync(c, configPath, handle, version, time, "console lines as shown").ConfigureAwait(false) : null;
        await SendAsync(c, "console", LogExport.Console(body.Lines, head), time).ConfigureAwait(false);
    }

    private static async Task<ExportHead> HeadAsync(HttpContext c, string configPath, ControlHandler handle, string version, TimeProvider time, string view) =>
        ExportHead.Build(ConfigLoader.Load(configPath), await ExportFacts.ReadAsync(handle.Invoke, c.RequestAborted).ConfigureAwait(false), version, time.GetLocalNow(), view);

    private static Task SendAsync(HttpContext c, string kind, string text, TimeProvider time)
    {
        c.Response.ContentType = "text/plain; charset=utf-8";
        c.Response.Headers.ContentDisposition = $"attachment; filename=\"{LogExport.FileName(kind, time.GetUtcNow())}\"";
        return c.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(text), c.RequestAborted).AsTask();
    }
}
