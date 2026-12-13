using McWod.App.Control;
using McWod.App.Settings;
using McWod.Core;
using McWod.Core.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves the Players page: the roster with the rights on the server, changed one player at a time.
/// </summary>
internal static class PlayersApi
{
    // action to list command
    private static readonly Dictionary<string, (string List, string Verb)> Table = new(StringComparer.Ordinal)
    {
        ["whitelist-add"] = ("whitelist", "add"),
        ["whitelist-remove"] = ("whitelist", "remove"),
        ["op"] = ("ops", "add"),
        ["deop"] = ("ops", "remove"),
        ["ban"] = ("bans", "add"),
        ["pardon"] = ("bans", "remove"),
    };

    /// <summary>
    /// Adds /api/players, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application to map the routes on, before the fallback.</param>
    /// <param name="service">The dashboard service providing the online names and the history.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="path">The path of config.yml, where the wake lists live.</param>
    public static void Map(WebApplication app, DashboardService service, ControlHandler handle, string path)
    {
        app.MapGet("/api/players", c => ViewAsync(c, service, handle, path));
        app.MapPost("/api/players/action", c => ActAsync(c, service, handle, path));
    }

    private static async Task ViewAsync(HttpContext c, DashboardService service, ControlHandler handle, string path)
    {
        var server = ConfigLoader.LoadFile(path).Servers[0];

        var snap = service.Snapshot;
        var (reply, details) = (await handle("player-lists", [], c.RequestAborted).ConfigureAwait(false), await handle("player-details", [], c.RequestAborted).ConfigureAwait(false));
        var (wakeListed, rconLock) = (server.WakeList.Count > 0, Locks.Online(snap.Status));
        if (reply is not PlayerListsReply lists)
        {
            await Respond.Json(c, new PlayersView([], null, wakeListed, rconLock, reply.Error ?? "failed"), WebJsonContext.Default.PlayersView).ConfigureAwait(false);
            return;
        }

        var rows = PlayersView.Rows(lists, snap.Status?.Players ?? [], snap.History?.Players ?? [], (details as PlayerDetailsReply)?.Details ?? [], server);
        var view = new PlayersView(rows, lists.WhitelistOn, wakeListed, rconLock, null);
        await Respond.Json(c, view, WebJsonContext.Default.PlayersView).ConfigureAwait(false);
    }

    // 400 bad name/reason/action, 409 locked or refused (the reason is the body), else the control reply
    private static async Task ActAsync(HttpContext c, DashboardService service, ControlHandler handle, string path)
    {
        if (await Respond.Body(c, WebJsonContext.Default.PlayerAction).ConfigureAwait(false) is not { } a)
        {
            return;
        }

        if (!PlayerName.IsValid(a.Name))
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, PlayerName.NotAName(a.Name)).ConfigureAwait(false);
            return;
        }

        if (a.Reason.Length > 0 && !(a.Action == "ban" && PlayerName.IsValidReason(a.Reason)))
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, PlayerName.ReasonRule).ConfigureAwait(false);
            return;
        }

        if (a.Action == "kick" && Locks.Online(service.Snapshot.Status) is { } why)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, char.ToUpperInvariant(why[0]) + why[1..] + ".").ConfigureAwait(false);
            return;
        }

        var reply = a.Action switch
        {
            "kick" => await handle("rcon", ["kick " + a.Name], c.RequestAborted).ConfigureAwait(false),
            "wake-yes" or "wake-no" or "wake-default" => Wake(path, a),
            _ when Table.ContainsKey(a.Action) => await ChangeAsync(a, handle, c.RequestAborted).ConfigureAwait(false),
            _ => null,
        };
        if (reply is null)
        {
            await Respond.Text(c, StatusCodes.Status404NotFound, "Unknown action.").ConfigureAwait(false);
            return;
        }

        service.Poke();
        if (!reply.Ok)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, reply.Error ?? "failed").ConfigureAwait(false);
            return;
        }

        await Respond.Json(c, reply, ControlJsonContext.Default.ControlResponse).ConfigureAwait(false);
    }

    private static Task<ControlResponse> ChangeAsync(PlayerAction a, ControlHandler handle, CancellationToken ct)
    {
        var (list, verb) = Table[a.Action];
        string[] reason = a.Reason.Length > 0 ? [a.Reason] : [];
        return handle(list, [verb, a.Name, .. reason], ct);
    }

    private static ControlResponse Wake(string path, PlayerAction a)
    {
        try
        {
            ConfigFile.Update(path, cfg =>
            {
                var server = cfg.Servers[0];
                foreach (var list in new[] { server.WakeList, server.WakeBlacklist })
                {
                    list.RemoveAll(n => n.Equals(a.Name, StringComparison.OrdinalIgnoreCase));
                }

                if (a.Action != "wake-default")
                {
                    (a.Action == "wake-yes" ? server.WakeList : server.WakeBlacklist).Add(a.Name);
                }
            });
        }
        catch (ConfigException e)
        {
            return new ControlResponse { Error = e.Message };
        }

        return new TextReply { Ok = true, Message = $"Wake right of {a.Name} saved, it counts right away." };
    }
}
