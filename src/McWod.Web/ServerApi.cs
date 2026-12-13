using System.Text.Json;
using McWod.App.Control;
using McWod.App.Settings;
using McWod.App.Worlds;
using McWod.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves the Server page: the form, the check of edits, the save and the version lists. All rules come from <see cref="ServerForm"/>.
/// </summary>
internal static class ServerApi
{
    private const string Waiting = "Waiting for the server: wake it once so McWOD can read its settings.";
    private static readonly string[] Types = ["VANILLA", "PAPER", "FABRIC", "FORGE"];

    /// <summary>
    /// Adds /api/server, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application to map the routes on, before the fallback.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="configPath">The path of config.yml; the history sits beside it.</param>
    /// <param name="versions">The version lists per server type.</param>
    /// <param name="time">The clock for the last-backup text.</param>
    public static void Map(WebApplication app, ControlHandler handle, string configPath, VersionLists versions, TimeProvider time)
    {
        app.MapGet("/api/server", c => ViewAsync(c, handle, configPath));
        app.MapPost("/api/server/check", c => CheckAsync(c, handle, time));
        app.MapPost("/api/server/save", c => SaveAsync(c, handle, configPath, versions));
        app.MapGet("/api/server/versions", c => VersionsAsync(c, versions));
    }

    /// <summary>
    /// Reads the server properties, the status, the rules and the per-world settings in one pass.
    /// </summary>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="world">The world to edit, or null for the selected one.</param>
    /// <param name="ct">The token that cancels the load.</param>
    /// <returns>
    /// The form and a null error; a null form with a null error when the properties are not readable (the server never woke); or a null form with the reason that world cannot be edited.
    /// </returns>
    internal static async Task<(ServerForm? Form, string? Error)> LoadAsync(ControlHandler handle, string? world, CancellationToken ct)
    {
        if (await handle("props", [], ct).ConfigureAwait(false) is not PropsReply props)
        {
            return (null, null);
        }

        var status = await handle("status", [], ct).ConfigureAwait(false);
        var rules = await handle("gameplay", [], ct).ConfigureAwait(false);

        // after the rules: reading them takes over what was changed in the game
        var reply = await handle("world-settings", [], ct).ConfigureAwait(false);
        var worlds = reply as WorldSettingsReply;
        if (world is not null && (worlds is null || !worlds.Worlds.Contains(world)))
        {
            return (null, worlds is null ? "Could not read the worlds: " + reply.Error : $"No world {WorldName.Shown(world)}.");
        }

        return (new ServerForm(props.Props, status as StatusReply, (rules as GameplayReply)?.Values, rules.Ok ? null : rules.Error, worlds, world), null);
    }

    /// <summary>
    /// Runs one control command as a save step.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="words">The command and its arguments.</param>
    /// <returns>
    /// A step that runs the command and gives null, or the reason it failed.
    /// </returns>
    internal static Func<Task<string?>> Send(HttpContext c, ControlHandler handle, string[] words) => async () =>
    {
        var r = await handle(words[0], words[1..], c.RequestAborted).ConfigureAwait(false);
        return r.Ok ? null : r.Error ?? "failed";
    };

    /// <summary>
    /// Runs the save steps. Each step that went through is in the history, also when a later one fails, which is answered with 409.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="configPath">The path of config.yml; the history sits beside it.</param>
    /// <param name="form">The form holding the edits.</param>
    /// <param name="steps">The settings and the function writing each.</param>
    /// <returns>
    /// The ids of the saved fields, or null when the request was already answered.
    /// </returns>
    internal static async Task<List<string>?> WriteAsync(HttpContext c, string configPath, SettingsForm form, IReadOnlyList<(ISettingValue[] Settings, Func<Task<string?>> Write)> steps)
    {
        var ids = new List<string>();
        var error = await SaveFlow.WriteAsync(steps, saved =>
        {
            ids.AddRange(form.Entries.Where(e => saved.Contains(e.Setting)).Select(e => e.Field.Id));
            SettingsHistory.Record(configPath, form, saved);
        }).ConfigureAwait(false);
        if (error is null)
        {
            return ids;
        }

        await FailedAsync(c, error, ids).ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Answers 400 with the first bad edit or 409 with the first locked one, and the save does not go on then.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="form">The form holding the edits.</param>
    /// <returns>
    /// True when the request was answered and the caller must stop; otherwise, false.
    /// </returns>
    internal static async Task<bool> RefusedAsync(HttpContext c, SettingsForm form)
    {
        if ((form.FirstError ?? form.LockedEdit) is not { } error)
        {
            return false;
        }

        await Respond.Text(c, form.Invalid ? StatusCodes.Status400BadRequest : StatusCodes.Status409Conflict, error).ConfigureAwait(false);
        return true;
    }

    private static async Task ViewAsync(HttpContext c, ControlHandler handle, string configPath)
    {
        var (form, error) = await LoadAsync(handle, c.Request.Query["world"].FirstOrDefault(), c.RequestAborted).ConfigureAwait(false);
        if (error is not null)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, error).ConfigureAwait(false);
            return;
        }

        if (form is null)
        {
            await Respond.Json(c, new ServerView(false, Waiting, string.Empty, false, [], []), WebJsonContext.Default.ServerView).ConfigureAwait(false);
            return;
        }

        var fields = SettingsHistory.WithWaiting(configPath, form, form.Running ? await StartedAsync(handle, c.RequestAborted).ConfigureAwait(false) : null);

        // a group with nothing left for this version goes too, one without any fields says why in its note
        var groups = form.Groups.Where(g => fields.Any(f => f.Group == g.Id) || form.Fields.All(f => f.Group != g.Id));
        await Respond.Json(c, new ServerView(true, form.VersionNote, form.World, form.Running, [.. groups], fields, form.Target), WebJsonContext.Default.ServerView).ConfigureAwait(false);
    }

    // start of the boot, not its end: a change saved while booting may have come too late
    private static async Task<DateTimeOffset?> StartedAsync(ControlHandler handle, CancellationToken ct) =>
        await handle("history", [], ct).ConfigureAwait(false) is HistoryReply { History.LastSession: { End: null } s } ? s.Start.AddSeconds(-(s.BootSeconds ?? 0)) : null;

    // plugins and mods of the world without a version for the new game version or type; null = nothing to warn about. No answer from Modrinth is no all-clear
    private static async Task<string?> BreakingAsync(HttpContext c, ControlHandler handle, ServerForm form)
    {
        if (!form.Pending().Any(p => p.Words[0] is "world-build" or "set-version" or "set-type" or "set-type-version")
            || form.Fields.FirstOrDefault(f => f.Id == "version")?.Value is not { } version || (version.Trim() != "LATEST" && VersionLists.Parse(version.Trim()) is null))
        {
            return null;
        }

        var world = form.Target ?? (await handle("worlds", [], c.RequestAborted).ConfigureAwait(false) as WorldsReply)?.Worlds.FirstOrDefault(w => w.Selected)?.Name;
        var type = form.Fields.FirstOrDefault(f => f.Id == "type")?.Value;
        if (world is null)
        {
            return null;
        }

        var r = await handle("addon-breaking", type is { Length: > 0 } ? [world, version.Trim(), type.ToUpperInvariant()] : [world, version.Trim()], c.RequestAborted).ConfigureAwait(false);
        if (!r.Ok)
        {
            return "Could not check the plugins and mods: " + r.Error;
        }

        var broken = (r as AddonsReply)?.Addons ?? [];
        return broken.Length == 0 ? null : "Plugins and mods that will not be loaded any more: " + string.Join(", ", broken.Select(a => a.Name));
    }

    private static async Task CheckAsync(HttpContext c, ControlHandler handle, TimeProvider time)
    {
        if (await FormAsync(c, handle).ConfigureAwait(false) is not var (form, _, _))
        {
            return;
        }

        var check = form.Check();
        if (await BreakingAsync(c, handle, form).ConfigureAwait(false) is { } breaking)
        {
            check = check with { Warnings = [.. check.Warnings, breaking], Addons = true };
        }

        if (form.RiskNeedsBackup)
        {
            var backups = await handle("backups", [], c.RequestAborted).ConfigureAwait(false);
            check = check with { BackupNote = BackupAdvice.Note((backups as BackupsReply)?.Last, time.GetUtcNow(), backups.Ok) };
        }

        await Respond.Json(c, check, WebJsonContext.Default.FormCheck).ConfigureAwait(false);
    }

    // commands one by one, the first failure stops it; restart only after all went through
    private static async Task SaveAsync(HttpContext c, ControlHandler handle, string configPath, VersionLists versions)
    {
        if (await FormAsync(c, handle).ConfigureAwait(false) is not var (form, restart, body) || await RefusedAsync(c, form).ConfigureAwait(false))
        {
            return;
        }

        var pending = form.Pending();
        if (!body.AcceptAddons && await BreakingAsync(c, handle, form).ConfigureAwait(false) is { } breaking)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, breaking).ConfigureAwait(false);
            return;
        }

        var field = (string id) => form.Fields.FirstOrDefault(f => f.Id == id)?.Value;
        if (pending.Any(p => p.Words[0] is "world-build" or "set-version" or "set-type" or "set-type-version") && field("type") is { Length: > 0 } type && field("version") is { Length: > 0 } version
            && await versions.RefuseAsync(type.ToUpperInvariant(), version, c.RequestAborted).ConfigureAwait(false) is { } refused)
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, refused).ConfigureAwait(false);
            return;
        }

        if (await WriteAsync(c, configPath, form, [.. pending.Select(p => (p.Settings, Send(c, handle, p.Words)))]).ConfigureAwait(false) is not { } saved)
        {
            return;
        }

        if (restart && pending.Count > 0 && await handle("restart", [], c.RequestAborted).ConfigureAwait(false) is { Ok: false } bad)
        {
            await FailedAsync(c, "Saved, but the restart failed: " + bad.Error, saved).ConfigureAwait(false);
            return;
        }

        c.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    private static Task FailedAsync(HttpContext c, string error, List<string> saved)
    {
        c.Response.StatusCode = StatusCodes.Status409Conflict;
        return Respond.Json(c, new SaveFailure(error, [.. saved]), WebJsonContext.Default.SaveFailure);
    }

    private static async Task VersionsAsync(HttpContext c, VersionLists versions)
    {
        var type = c.Request.Query["type"].ToString().ToUpperInvariant();
        if (!Types.Contains(type))
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, "Unknown type.").ConfigureAwait(false);
            return;
        }

        try
        {
            await Respond.Json(c, (await versions.ListAsync(type, c.RequestAborted).ConfigureAwait(false)).ToArray(), WebJsonContext.Default.StringArray).ConfigureAwait(false);
        }
        catch (BackendException e)
        {
            await Respond.Text(c, StatusCodes.Status502BadGateway, e.Message).ConfigureAwait(false);
        }
    }

    // body + fresh form with the edits in; writes the error reply itself and returns null
    private static async Task<(ServerForm Form, bool Restart, FormSave Body)?> FormAsync(HttpContext c, ControlHandler handle)
    {
        if (await Respond.Body(c, WebJsonContext.Default.FormSave).ConfigureAwait(false) is not { } body)
        {
            return null;
        }

        var (form, error) = await LoadAsync(handle, body.World, c.RequestAborted).ConfigureAwait(false);
        if (form is null)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, error ?? Waiting).ConfigureAwait(false);
            return null;
        }

        form.Apply(body.Values);
        form.Reset(body.Reset);
        return (form, body.Restart, body);
    }
}
