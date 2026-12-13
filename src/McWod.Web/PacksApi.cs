using McWod.App.Control;
using McWod.App.Settings;
using McWod.App.Worlds;
using McWod.Worlds.Admin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace McWod.Web;

/// <summary>
/// Serves the datapacks of a world: list, switch on or off, add by link or from Modrinth, update, remove and upload. The locks of the buttons come with /api/worlds.
/// </summary>
internal static class PacksApi
{
    /// <summary>
    /// Adds /api/worlds/packs and /api/worlds/modrinth.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="handle">The handler that runs control commands.</param>
    public static void Map(WebApplication app, ControlHandler handle)
    {
        app.MapGet("/api/worlds/packs", c => ViewAsync(c, handle));
        app.MapGet("/api/worlds/modrinth", c => SearchAsync(c, handle));
        app.MapPost("/api/worlds/packs/toggle", c => ToggleAsync(c, handle));
        app.MapPost("/api/worlds/packs/add-url", c => AddUrlAsync(c, handle));
        app.MapPost("/api/worlds/packs/add-modrinth", c => ChangeAsync(c, handle, false, "datapack-modrinth", r => r.Slug));
        app.MapPost("/api/worlds/packs/update", c => ChangeAsync(c, handle, true, "datapack-update", r => r.Name));
        app.MapPost("/api/worlds/packs/remove", c => ChangeAsync(c, handle, true, "datapack-remove", r => r.Name));
        app.MapPost("/api/worlds/packs/upload", c => UploadAsync(c, handle));
        app.MapGet("/api/worlds/addons", c => AddonsAsync(c, handle));
        app.MapGet("/api/worlds/addon-plan", c => PlanAsync(c, handle));
        app.MapGet("/api/worlds/addon-search", c => SearchAsync(c, handle, "addon-browse"));
        app.MapPost("/api/worlds/addons/add", c => ChangeAsync(c, handle, false, "addon-add", r => r.Slug));
        app.MapPost("/api/worlds/addons/remove", c => ChangeAsync(c, handle, true, "addon-remove", r => r.Name));
    }

    private static async Task ViewAsync(HttpContext c, ControlHandler handle)
    {
        var world = c.Request.Query["world"].ToString();
        var read = await handle("datapacks", [world], c.RequestAborted).ConfigureAwait(false);
        if (!read.Ok)
        {
            await Respond.Text(c, StatusCodes.Status502BadGateway, "Could not read the datapacks: " + read.Error).ConfigureAwait(false);
            return;
        }

        var packs = (read as DatapacksReply)?.Datapacks ?? [];
        var check = packs.Any(p => p.ModrinthSlug is not null) ? await handle("datapack-updates", [world], c.RequestAborted).ConfigureAwait(false) : null;
        var updates = (check as DatapackUpdatesReply)?.Updates ?? [];
        var notes = packs.Select(p => (p.Name, Text: PackFacts.Note(p, updates))).Where(n => n.Text.Length > 0).ToDictionary(n => n.Name, n => n.Text);
        await Respond.Json(c, new PacksView(packs, updates, notes), WebJsonContext.Default.PacksView).ConfigureAwait(false);
    }

    private static async Task AddonsAsync(HttpContext c, ControlHandler handle)
    {
        var r = await handle("addons", [c.Request.Query["world"].ToString()], c.RequestAborted).ConfigureAwait(false);
        if (!r.Ok)
        {
            await Respond.Text(c, StatusCodes.Status502BadGateway, r.Error ?? "failed").ConfigureAwait(false);
            return;
        }

        await Respond.Json(c, (r as AddonsReply)?.Addons ?? [], WebJsonContext.Default.AddonInfoArray).ConfigureAwait(false);
    }

    // what an add would install, the question before it
    private static async Task PlanAsync(HttpContext c, ControlHandler handle)
    {
        var q = c.Request.Query;
        var r = await handle("addon-plan", [q["world"].ToString(), q["slug"].ToString()], c.RequestAborted).ConfigureAwait(false);
        if (!r.Ok)
        {
            await Respond.Text(c, StatusCodes.Status502BadGateway, r.Error ?? "failed").ConfigureAwait(false);
            return;
        }

        await Respond.Json(c, (r as TextReply)?.Message?.Split('\n') ?? [], WebJsonContext.Default.StringArray).ConfigureAwait(false);
    }

    private static async Task SearchAsync(HttpContext c, ControlHandler handle, string cmd = "modrinth-browse")
    {
        var q = c.Request.Query;

        // empty text = browse; the core command checks sort, category and offset
        string[] args = [Or(q["sort"], "downloads"), Or(q["category"], "-"), Or(q["offset"], "0"), q["q"].ToString().Trim()];
        if (cmd == "addon-browse")
        {
            args = [q["world"].ToString(), .. args];
        }

        var r = await handle(cmd, args, c.RequestAborted).ConfigureAwait(false);
        if (!r.Ok)
        {
            await Respond.Text(c, StatusCodes.Status502BadGateway, r.Error ?? "failed").ConfigureAwait(false);
            return;
        }

        await Respond.Json(c, (r as ModrinthReply)?.Hits ?? [], WebJsonContext.Default.ModrinthHitArray).ConfigureAwait(false);
    }

    private static string Or(string? value, string fallback) => string.IsNullOrEmpty(value) ? fallback : value;

    // on/off is never locked, the server saves it for the next start when it can not apply it now
    private static async Task ToggleAsync(HttpContext c, ControlHandler handle)
    {
        if (await Respond.Body(c, WebJsonContext.Default.PackRequest).ConfigureAwait(false) is { } body)
        {
            await WorldsApi.RunAsync(c, handle, body.Enabled ? "datapack-enable" : "datapack-disable", body.World, body.Name ?? string.Empty).ConfigureAwait(false);
        }
    }

    private static async Task AddUrlAsync(HttpContext c, ControlHandler handle)
    {
        if (await Respond.Body(c, WebJsonContext.Default.PackRequest).ConfigureAwait(false) is not { } body || await WorldsApi.LockedAsync(c, Locks.PackAdd(false, await WorldsApi.StatusAsync(c, handle).ConfigureAwait(false))).ConfigureAwait(false))
        {
            return;
        }

        if (PackFacts.NameFromUrl(body.Url ?? string.Empty) is not { } name)
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, PackFacts.LinkRule).ConfigureAwait(false);
            return;
        }

        await WorldsApi.RunAsync(c, handle, "datapack-add", body.World, name, body.Url!).ConfigureAwait(false);
    }

    // add from Modrinth, update, remove: one command on the world, swap = server asleep too; a new world shows no pack buttons
    private static async Task ChangeAsync(HttpContext c, ControlHandler handle, bool swap, string cmd, Func<PackRequest, string?> what)
    {
        if (await Respond.Body(c, WebJsonContext.Default.PackRequest).ConfigureAwait(false) is not { } body)
        {
            return;
        }

        var status = await WorldsApi.StatusAsync(c, handle).ConfigureAwait(false);
        if (await WorldsApi.LockedAsync(c, swap ? Locks.PackSwap(false, status) : Locks.PackAdd(false, status)).ConfigureAwait(false))
        {
            return;
        }

        await WorldsApi.RunAsync(c, handle, cmd, body.World, what(body) ?? string.Empty).ConfigureAwait(false);
    }

    // zip body parked in a temp file, checked, handed to the control command, deleted again
    private static async Task UploadAsync(HttpContext c, ControlHandler handle)
    {
        c.Features.Get<IHttpMaxRequestBodySizeFeature>()!.MaxRequestBodySize = PackFacts.UploadLimit;
        if (await WorldsApi.LockedAsync(c, Locks.PackAdd(false, await WorldsApi.StatusAsync(c, handle).ConfigureAwait(false))).ConfigureAwait(false))
        {
            return;
        }

        Directory.CreateDirectory(PackFacts.UploadDir);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(PackFacts.UploadDir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var path = Path.Combine(PackFacts.UploadDir, Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                await c.Request.Body.CopyToAsync(file, c.RequestAborted).ConfigureAwait(false);
                if (PackFacts.CheckUpload(file) is { } problem)
                {
                    await Respond.Text(c, StatusCodes.Status400BadRequest, problem).ConfigureAwait(false);
                    return;
                }
            }

            await WorldsApi.RunAsync(c, handle, "datapack-upload", c.Request.Query["world"].ToString(), c.Request.Query["name"].ToString(), path).ConfigureAwait(false);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
