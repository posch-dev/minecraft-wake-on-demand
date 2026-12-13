using McWod.App.Control;
using McWod.App.Look;
using McWod.App.Settings;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Look;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace McWod.Web;

/// <summary>
/// Serves the look page: badge and MOTD form (rules from <see cref="LookForm"/>), icons rendered by core, and upload of the cropped icon.
/// </summary>
internal static class LookApi
{
    private const int UploadLimit = 256 * 1024;
    private const string UploadName = "look-icon.png";

    /// <summary>
    /// Adds /api/look, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="path">The path of config.yml; its folder is the data directory.</param>
    /// <param name="handle">The handler that runs control commands, used for the MOTD variables.</param>
    /// <param name="worldIcon">A function returning the picture file of the active world item, or null when there is none.</param>
    /// <param name="worlds">The store of what each world has of its own.</param>
    public static void Map(WebApplication app, string path, ControlHandler handle, Func<string?> worldIcon, LookStore worlds)
    {
        app.MapGet("/api/look/variables", c => WebHost.Command(c, handle, "motd-variables"));
        app.MapGet("/api/look", c => ViewAsync(c, path, handle, worlds));
        app.MapPost("/api/look/check", async c =>
        {
            if (await FormAsync(c, path, handle, worlds) is { } form)
            {
                await Respond.Json(c, form.Check(), WebJsonContext.Default.FormCheck).ConfigureAwait(false);
            }
        });
        app.MapPost("/api/look/save", c => SaveAsync(c, path, handle, worlds));
        app.MapPost("/api/look/preview", c => PreviewAsync(c, path, handle, worldIcon, worlds));
        app.MapGet("/api/look/icon/{state}", c => IconAsync(c, path, handle, worldIcon, worlds));
        app.MapPost("/api/look/icon", c => UploadAsync(c, path, null, handle, worlds));
        app.MapPost("/api/look/icon/remove", c => RemoveAsync(c, path, null, handle, worlds));
        app.MapPost("/api/look/icon/{state}", c => UploadAsync(c, path, StateOf(c), handle, worlds));
        app.MapPost("/api/look/icon/{state}/remove", c => RemoveAsync(c, path, StateOf(c), handle, worlds));
    }

    private static async Task ViewAsync(HttpContext c, string path, ControlHandler handle, LookStore worlds)
    {
        var (ok, target) = await TargetAsync(c, handle, c.Request.Query["world"].FirstOrDefault()).ConfigureAwait(false);
        if (!ok || await Load(c, path, [], worlds, target).ConfigureAwait(false) is not { } form)
        {
            return;
        }

        await Respond.Json(c, new ServerView(true, null, string.Empty, false, [.. form.Groups], [.. form.Fields], form.Target), WebJsonContext.Default.ServerView).ConfigureAwait(false);
    }

    private static async Task SaveAsync(HttpContext c, string path, ControlHandler handle, LookStore worlds)
    {
        if (await FormAsync(c, path, handle, worlds) is not { } form || await ServerApi.RefusedAsync(c, form).ConfigureAwait(false))
        {
            return;
        }

        ConfigFile.Update(path, form.Write);
        form.WriteOwn();
        SettingsHistory.Record(path, form);

        c.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    private static async Task PreviewAsync(HttpContext c, string path, ControlHandler handle, Func<string?> worldIcon, LookStore worlds)
    {
        if (await FormAsync(c, path, handle, worlds) is not { } form)
        {
            return;
        }

        var saved = Saved(path);
        if (form.Target is { } named)
        {
            saved = saved.With(k => worlds.Own(named, k));
        }

        var (file, kind) = BaseIcon(path, saved, form.Look.IconSource, worldIcon());
        var values = MotdVariablesReply.OrExamples(await handle("motd-variables", [], c.RequestAborted).ConfigureAwait(false)).Values();
        var lines = (IconState s) => MotdRuns.Motd(form.Motd(s), values).Select(l => l.Select(r => new MotdRun(r.Text, r.Color, r.Format)).ToArray()).ToArray();
        var view = new LookPreviewView(kind, file is null ? "0" : File.GetLastWriteTimeUtc(file).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture), lines(IconState.Asleep), lines(IconState.Waking), lines(IconState.Online), HasOwn(saved.IconAsleep), HasOwn(saved.IconWaking));
        await Respond.Json(c, view, WebJsonContext.Default.LookPreviewView).ConfigureAwait(false);
    }

    private static bool HasOwn(string file) => file.Length > 0 && IconFiles.Loads(file);

    // the field ids are the query keys, so the edits of the form render without being saved
    private static async Task IconAsync(HttpContext c, string path, ControlHandler handle, Func<string?> worldIcon, LookStore worlds)
    {
        if (!Enum.TryParse<IconState>((string?)c.Request.RouteValues["state"], true, out var state))
        {
            await Respond.Text(c, StatusCodes.Status404NotFound, "Unknown state.").ConfigureAwait(false);
            return;
        }

        var (ok, target) = await TargetAsync(c, handle, c.Request.Query["world"].FirstOrDefault()).ConfigureAwait(false);
        if (!ok || await Load(c, path, c.Request.Query.Where(q => q.Key != "world").ToDictionary(q => q.Key, q => q.Value.ToString()), worlds, target).ConfigureAwait(false) is not { } form)
        {
            return;
        }

        var saved = Saved(path);
        if (target is { } named)
        {
            saved = saved.With(k => worlds.Own(named, k));
        }

        var own = state switch { IconState.Asleep => saved.IconAsleep, IconState.Waking => saved.IconWaking, _ => string.Empty };
        var file = BaseIcon(path, saved, form.Look.IconSource, worldIcon()).File;
        if (IconFiles.Png(own, file, state, form.Look) is not { } png)
        {
            await Respond.Text(c, StatusCodes.Status404NotFound, "No icon.").ConfigureAwait(false);
            return;
        }

        c.Response.ContentType = "image/png";
        c.Response.Headers.CacheControl = "no-cache";
        await c.Response.Body.WriteAsync(png, c.RequestAborted).ConfigureAwait(false);
    }

    // the body is checked by what is in it, then written again as a clean png; the config points at that file
    private static async Task UploadAsync(HttpContext c, string path, IconState? only, ControlHandler handle, LookStore worlds)
    {
        var (ok, world) = await IconTargetAsync(c, only, handle).ConfigureAwait(false);
        if (!ok)
        {
            return;
        }

        c.Features.Get<IHttpMaxRequestBodySizeFeature>()!.MaxRequestBodySize = UploadLimit;
        using var body = new MemoryStream();
        try
        {
            await c.Request.Body.CopyToAsync(body, c.RequestAborted).ConfigureAwait(false);
        }
        catch (BadHttpRequestException)
        {
            await Respond.Text(c, StatusCodes.Status413PayloadTooLarge, "The icon is too big (256 KB at most).").ConfigureAwait(false);
            return;
        }

        if (IconFiles.Clean(body.ToArray(), out var error) is not { } icon)
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, error).ConfigureAwait(false);
            return;
        }

        var file = OwnFile(path, only, world);
        try
        {
            OwnerOnlyFile.Replace(file, icon, shared: true);
            if (world is null)
            {
                ConfigFile.Update(path, cfg => SetIcon(cfg.Servers[0].Look, only, file));
            }
            else
            {
                worlds.Set(world, IconId(only), file);
            }
        }
        catch (Exception e) when (e is ConfigException or IOException or UnauthorizedAccessException)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, e.Message).ConfigureAwait(false);
            return;
        }

        c.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    // back to Minecraft's default, the uploaded file goes too (a file set by hand in config.yml stays)
    private static async Task RemoveAsync(HttpContext c, string path, IconState? only, ControlHandler handle, LookStore worlds)
    {
        var (ok, world) = await IconTargetAsync(c, only, handle).ConfigureAwait(false);
        if (!ok)
        {
            return;
        }

        try
        {
            if (world is null)
            {
                ConfigFile.Update(path, cfg => SetIcon(cfg.Servers[0].Look, only, string.Empty));
            }
            else
            {
                worlds.Set(world, IconId(only), null);
            }

            File.Delete(OwnFile(path, only, world));
        }
        catch (Exception e) when (e is ConfigException or IOException or UnauthorizedAccessException)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, e.Message).ConfigureAwait(false);
            return;
        }

        c.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    // body + the file as it is now with the edits in; writes the error reply itself and returns null
    private static async Task<LookForm?> FormAsync(HttpContext c, string path, ControlHandler handle, LookStore worlds)
    {
        if (await Respond.Body(c, WebJsonContext.Default.FormSave).ConfigureAwait(false) is not { } body)
        {
            return null;
        }

        var (ok, target) = await TargetAsync(c, handle, body.World).ConfigureAwait(false);
        return ok ? await Load(c, path, body.Values, worlds, target).ConfigureAwait(false) : null;
    }

    // online has no icon file of its own; writes the error reply itself
    private static async Task<(bool Ok, string? World)> IconTargetAsync(HttpContext c, IconState? only, ControlHandler handle)
    {
        var (ok, world) = await TargetAsync(c, handle, c.Request.Query["world"].FirstOrDefault()).ConfigureAwait(false);
        if (ok && only == IconState.Online)
        {
            await Respond.Text(c, StatusCodes.Status404NotFound, "Unknown state.").ConfigureAwait(false);
            return (false, null);
        }

        return (ok, world);
    }

    // world to edit: the one asked for, else the playing one; null = worlds not readable, the config counts; writes the error reply itself
    private static async Task<(bool Ok, string? Target)> TargetAsync(HttpContext c, ControlHandler handle, string? world)
    {
        var reply = await handle("world-settings", [], c.RequestAborted).ConfigureAwait(false);
        if (reply is WorldSettingsReply { Worlds: var all } w && (world is null || all.Contains(world)))
        {
            return (true, world ?? w.Current);
        }

        if (world is null)
        {
            return (true, null);
        }

        await Respond.Text(c, StatusCodes.Status409Conflict, reply is WorldSettingsReply ? $"No world {WorldName.Shown(world)}." : "Could not read the worlds: " + reply.Error).ConfigureAwait(false);
        return (false, null);
    }

    private static async Task<LookForm?> Load(HttpContext c, string path, Dictionary<string, string> edits, LookStore worlds, string? target)
    {
        var form = new LookForm(ConfigLoader.LoadFile(path), worlds, target);
        form.Apply(edits);
        return form;
    }

    private static LookConfig Saved(string path) => ConfigLoader.LoadFile(path).Servers[0].Look;

    // null = the master icon; a world's file name is its name in hex, so no name can leave the folder
    private static string OwnFile(string path, IconState? state, string? world = null) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, (state ?? (world is null ? null : IconState.Online)) is { } s ? $"look-icon-{s.ToString().ToLowerInvariant()}{(world is null ? string.Empty : "-" + Convert.ToHexStringLower(System.Text.Encoding.UTF8.GetBytes(world)))}.png" : UploadName);

    private static string IconId(IconState? state) => state switch { IconState.Asleep => "icon-asleep", IconState.Waking => "icon-waking", _ => "icon" };

    private static void SetIcon(LookConfig look, IconState? state, string file)
    {
        switch (state)
        {
            case IconState.Asleep: look.IconAsleep = file; break;
            case IconState.Waking: look.IconWaking = file; break;
            default: look.Icon = file; break;
        }
    }

    private static IconState? StateOf(HttpContext c) =>
        Enum.TryParse<IconState>((string?)c.Request.RouteValues["state"], true, out var s) ? s : IconState.Online;

    // own icon first, else the cached Minecraft default; the same order the proxy uses
    private static (string? File, string Kind) BaseIcon(string path, LookConfig saved, string? source = null, string? worldIcon = null)
    {
        if ((source ?? saved.EffectiveIconSource()) == "world" && worldIcon is not null)
        {
            return (worldIcon, "world");
        }

        var fallback = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, IconFiles.DefaultName);
        if (saved.Icon.Length > 0 && (source ?? saved.EffectiveIconSource()) == "custom")
        {
            return (saved.Icon, !IconFiles.Loads(saved.Icon) ? "broken" : "custom");
        }

        return File.Exists(fallback) ? (fallback, "default") : (null, "none");
    }
}
