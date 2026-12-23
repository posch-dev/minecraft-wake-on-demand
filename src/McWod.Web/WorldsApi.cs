using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using McWod.App.Control;
using McWod.App.Look;
using McWod.App.Settings;
using McWod.App.Worlds;
using McWod.Core;
using McWod.Worlds.Admin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves the Worlds page: list, use, new and delete.
/// </summary>
internal static class WorldsApi
{
    /// <summary>
    /// The maximum number of world reads at the same time.
    /// </summary>
    internal const int Parallel = 4;

    private const string FieldHeader = "X-Error-Field";

    /// <summary>
    /// Adds /api/worlds, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application to map the routes on, before the fallback.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="time">The clock for the last-backup text.</param>
    /// <param name="dataDir">The data directory, for the items a world can have.</param>
    /// <param name="versions">The version lists; the version of a new world must be in one.</param>
    public static void Map(WebApplication app, ControlHandler handle, TimeProvider time, string dataDir, VersionLists versions)
    {
        app.MapGet("/api/worlds", c => ViewAsync(c, handle));
        app.MapGet("/api/worlds/backup-note", c => NoteAsync(c, handle, time));
        app.MapPost("/api/worlds/use", c => UseAsync(c, handle));
        app.MapPost("/api/worlds/new", c => CreateAsync(c, handle, dataDir, versions));
        app.MapGet("/api/worlds/new-fields", c => FieldsAsync(c, handle));
        app.MapPost("/api/worlds/rename", c => RenameAsync(c, handle));
        app.MapPost("/api/worlds/delete", c => DeleteAsync(c, handle));
        PacksApi.Map(app, handle);
    }

    /// <summary>
    /// Runs one control command and writes its reply as JSON, or the error as 409.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="cmd">The control command to run.</param>
    /// <param name="args">The arguments of the command.</param>
    /// <returns>
    /// True when the command went through; otherwise, false.
    /// </returns>
    internal static async Task<bool> RunAsync(HttpContext c, ControlHandler handle, string cmd, params string[] args)
    {
        var r = await handle(cmd, args, c.RequestAborted).ConfigureAwait(false);
        if (!r.Ok)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, r.Error ?? "failed").ConfigureAwait(false);
            return false;
        }

        await Respond.Json(c, r, ControlJsonContext.Default.ControlResponse).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Returns the latest status, or null when it cannot be read.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="args">The arguments of the status command; "pc" also asks whether the PC is asleep.</param>
    /// <returns>
    /// The status reply, or null when it cannot be read.
    /// </returns>
    internal static async Task<StatusReply?> StatusAsync(HttpContext c, ControlHandler handle, params string[] args) =>
        await handle("status", args, c.RequestAborted).ConfigureAwait(false) as StatusReply is { Ok: true } s ? s : null;

    /// <summary>
    /// Answers 409 with the reason, capitalized and ended with a full stop, when there is one.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="reason">The reason from the locks, or null when there is none.</param>
    /// <returns>
    /// True when the action was locked and answered with 409; otherwise, false.
    /// </returns>
    internal static async Task<bool> LockedAsync(HttpContext c, string? reason)
    {
        if (reason is not null)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, char.ToUpperInvariant(reason[0]) + reason[1..] + ".").ConfigureAwait(false);
        }

        return reason is not null;
    }

    private static async Task ViewAsync(HttpContext c, ControlHandler handle)
    {
        var list = await handle("worlds", [], c.RequestAborted).ConfigureAwait(false);
        if (!list.Ok)
        {
            await Respond.Text(c, StatusCodes.Status502BadGateway, "Could not read the worlds: " + list.Error).ConfigureAwait(false);
            return;
        }

        var status = await StatusAsync(c, handle).ConfigureAwait(false);
        var worlds = list is WorldsReply w ? w.Worlds : [];
        var locks = new Dictionary<string, string>();
        if (Locks.StoppedAndIdle(status) is { } why)
        {
            locks["use"] = locks["new"] = locks["rename"] = locks["delete"] = why;
        }
        else if (worlds.Length < 2)
        {
            locks["delete"] = "no other world";
        }

        var isNew = (worlds.FirstOrDefault(w => w.Selected) ?? worlds.FirstOrDefault())?.IsNew == true;
        if (Locks.PackAdd(isNew, status) is { } add)
        {
            locks["pack-add"] = add;
        }

        if (Locks.PackSwap(isNew, status) is { } swap)
        {
            locks["pack-swap"] = swap;
        }

        var details = new Dictionary<string, WorldDetail>();

        // each call is an SSH connection to the server PC: a few at once, sshd turns away too many new ones (MaxStartups)
        using var gate = new SemaphoreSlim(Parallel);
        var settingsCall = handle("world-settings", [], c.RequestAborted);
        var replies = await Task.WhenAll(worlds.Select(async world =>
        {
            await gate.WaitAsync(c.RequestAborted).ConfigureAwait(false);
            try
            {
                return await handle("datapacks", [world.Name], c.RequestAborted).ConfigureAwait(false);
            }
            finally
            {
                gate.Release();
            }
        })).ConfigureAwait(false);
        var settings = await settingsCall.ConfigureAwait(false) as WorldSettingsReply;
        for (var i = 0; i < worlds.Length; i++)
        {
            var world = worlds[i];

            // a world that can not be read has no packs, the rest of the list still shows
            var packs = replies[i] as DatapacksReply;
            var own = settings?.Own.GetValueOrDefault(world.Name) ?? [];
            var pack = new Dictionary<string, string>();
            if (Locks.PackAdd(world.IsNew, status) is { } a)
            {
                pack["pack-add"] = a;
            }

            if (Locks.PackSwap(world.IsNew, status) is { } s)
            {
                pack["pack-swap"] = s;
            }

            var hardcore = own.GetValueOrDefault(Gameplay.Hardcore);
            details[world.Name] = new WorldDetail(hardcore == "true", own, packs?.Datapacks ?? [], pack);
        }

        await Respond.Json(c, new WorldsView(worlds, status?.Busy, locks, details), WebJsonContext.Default.WorldsView).ConfigureAwait(false);
    }

    private static async Task NoteAsync(HttpContext c, ControlHandler handle, TimeProvider time)
    {
        var r = await handle("backups", [], c.RequestAborted).ConfigureAwait(false);
        await Respond.Json(c, new BackupNoteView(BackupAdvice.Note((r as BackupsReply)?.Last, time.GetUtcNow(), r.Ok)), WebJsonContext.Default.BackupNoteView).ConfigureAwait(false);
    }

    private static async Task UseAsync(HttpContext c, ControlHandler handle)
    {
        if (await Respond.Body(c, WebJsonContext.Default.WorldRequest).ConfigureAwait(false) is not { } body || await LockedAsync(c, Locks.StoppedAndIdle(await StatusAsync(c, handle).ConfigureAwait(false))).ConfigureAwait(false))
        {
            return;
        }

        await RunAsync(c, handle, "world-select", body.Name).ConfigureAwait(false);
    }

    private static async Task CreateAsync(HttpContext c, ControlHandler handle, string dataDir, VersionLists versions)
    {
        if (await Respond.Body(c, WebJsonContext.Default.NewWorldRequest).ConfigureAwait(false) is not { } body)
        {
            return;
        }

        var status = await StatusAsync(c, handle).ConfigureAwait(false);
        if (await LockedAsync(c, Locks.StoppedAndIdle(status)).ConfigureAwait(false))
        {
            return;
        }

        var worlds = (await handle("worlds", [], c.RequestAborted).ConfigureAwait(false) as WorldsReply)?.Worlds ?? [];

        // everything is checked before the first props-set, a refused world must not leave level-type behind
        var type = NewWorld.LevelTypes.FirstOrDefault(t => t.Equals(body.Type, StringComparison.OrdinalIgnoreCase));
        var serverType = body.ServerType?.ToUpperInvariant();
        var problem = NewWorld.Check(body.Name, body.Seed, worlds.Select(w => w.Name)) ?? (type is null ? "Unknown world type." : null) ?? (serverType is null || NewWorld.ServerTypes.Contains(serverType) ? null : "Unknown server type.") ?? (body.Version is null || NewWorld.VersionOk(body.Version) ? null : "Bad version.") ?? ItemProblem(body.Item, worlds, dataDir) ?? await VersionProblemAsync(c, handle, versions, body).ConfigureAwait(false);
        if (problem is not null)
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, problem).ConfigureAwait(false);
            return;
        }

        var old = await handle("props", [], c.RequestAborted).ConfigureAwait(false);
        if (old is not PropsReply { Props: var props })
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, old.Error ?? "failed").ConfigureAwait(false);
            return;
        }

        var version = body.Version ?? props.GetValueOrDefault("env.VERSION");
        if (NewWorld.CheckSettings(body.Settings ?? [], VersionLists.Parse(version) ?? VersionLists.Parse(status?.Version), version ?? "this version") is { } bad)
        {
            await RefusedAsync(c, bad).ConfigureAwait(false);
            return;
        }

        // no cancel from here on, a closed tab must not leave half of it
        var reply = new ControlResponse { Ok = true };
        foreach (var (cmd, args) in NewWorld.Calls(body.Name, body.Seed, type!, body.Structures, body.Hardcore, body.Item, body.Settings, body.Version, serverType))
        {
            var r = await handle(cmd, args, CancellationToken.None).ConfigureAwait(false);
            if (!r.Ok)
            {
                if ((await handle("worlds", [], CancellationToken.None).ConfigureAwait(false) as WorldsReply)?.Worlds.Any(w => w.Name == body.Name) != true)
                {
                    await handle("props-set", ["level-type", props.GetValueOrDefault("level-type", "normal")], CancellationToken.None).ConfigureAwait(false);
                    await handle("props-set", ["generate-structures", props.GetValueOrDefault("generate-structures", "true")], CancellationToken.None).ConfigureAwait(false);
                }

                await RefusedAsync(c, r.Error ?? "failed").ConfigureAwait(false);
                return;
            }

            reply = r;
        }

        await Respond.Json(c, reply, ControlJsonContext.Default.ControlResponse).ConfigureAwait(false);
    }

    // "field: text" from the core: the field goes in a header, the body stays the plain text the old popup shows
    private static Task RefusedAsync(HttpContext c, string error)
    {
        var field = error.Split(':', 2) is [var f, _] && (Gameplay.WorldKeys.Contains(f) || f is "version" or "type") ? f : null;
        c.Response.Headers[FieldHeader] = field;
        return Respond.Text(c, field is null ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest, error);
    }

    // the server type comes from the request, else from what the server runs now
    private static async Task<string?> VersionProblemAsync(HttpContext c, ControlHandler handle, VersionLists versions, NewWorldRequest body)
    {
        if (body.Version is not { Length: > 0 } version)
        {
            return null;
        }

        var type = body.ServerType ?? (await handle("props", [], c.RequestAborted).ConfigureAwait(false) as PropsReply)?.Props.GetValueOrDefault("env.TYPE");
        return type is null ? null : await versions.RefuseAsync(type.ToUpperInvariant(), version, c.RequestAborted).ConfigureAwait(false);
    }

    /// <summary>
    /// Answers GET /api/worlds/new-fields?version= with the game settings a new world of that version has, with the defaults, like Game settings.
    /// </summary>
    private static async Task FieldsAsync(HttpContext c, ControlHandler handle)
    {
        if (await handle("props", [], c.RequestAborted).ConfigureAwait(false) is not PropsReply props)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, "Waiting for the server: wake it once so McWOD can read its settings.").ConfigureAwait(false);
            return;
        }

        // the server's own values are not the defaults of a new world
        var shown = props.Props.Where(p => !Gameplay.WorldKeys.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value);
        if (c.Request.Query["version"].FirstOrDefault() is { } version)
        {
            if (!NewWorld.VersionOk(version))
            {
                await Respond.Text(c, StatusCodes.Status400BadRequest, "Unknown version.").ConfigureAwait(false);
                return;
            }

            shown["env.VERSION"] = version;
        }

        var form = new ServerForm(shown, null, NewWorld.Defaults(VersionLists.Parse(WorldFacts.VersionText(shown, null))));
        var fields = form.Fields.Where(f => f.Game).ToArray();
        await Respond.Json(c, new ServerView(true, form.VersionNote, form.World, false, [.. form.Groups.Where(g => fields.Any(f => f.Group == g.Id))], fields), WebJsonContext.Default.ServerView).ConfigureAwait(false);
    }

    // checked before the props are set, the core checks again
    private static string? ItemProblem(string? item, WorldInfo[] worlds, string dataDir) =>
        item is null ? null
        : !ItemPictures.Usable(dataDir).Any(i => i.Id == item) ? "Unknown item."
        : worlds.FirstOrDefault(w => w.Item == item) is { } other ? $"That item is taken by {WorldName.Shown(other.Name)}."
        : null;

    private static async Task RenameAsync(HttpContext c, ControlHandler handle)
    {
        if (await Respond.Body(c, WebJsonContext.Default.WorldRenameRequest).ConfigureAwait(false) is not { } body || await LockedAsync(c, Locks.StoppedAndIdle(await StatusAsync(c, handle).ConfigureAwait(false))).ConfigureAwait(false))
        {
            return;
        }

        await RunAsync(c, handle, "world-rename", body.Name, body.To).ConfigureAwait(false);
    }

    // the active world never goes, that is the one the server loads
    private static async Task DeleteAsync(HttpContext c, ControlHandler handle)
    {
        if (await Respond.Body(c, WebJsonContext.Default.WorldRequest).ConfigureAwait(false) is not { } body || await LockedAsync(c, Locks.StoppedAndIdle(await StatusAsync(c, handle).ConfigureAwait(false))).ConfigureAwait(false))
        {
            return;
        }

        var worlds = (await handle("worlds", [], c.RequestAborted).ConfigureAwait(false) as WorldsReply)?.Worlds ?? [];
        if (!worlds.Any(w => w.Name == body.Name && !w.Selected))
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, "Only another world than the active one can be deleted.").ConfigureAwait(false);
            return;
        }

        await RunAsync(c, handle, "world-delete", body.Name).ConfigureAwait(false);
    }
}
