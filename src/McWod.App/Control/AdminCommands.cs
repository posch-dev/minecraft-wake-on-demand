using McWod.Core;
using McWod.Notify.History;
using McWod.Power.Server;
using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Handles stats, backups, history and the generic wrapper changes. It has to be asked last because it accepts any change verb.
/// </summary>
/// <param name="server">The server instance, used for its state and config.</param>
/// <param name="admin">The wrapper admin.</param>
/// <param name="history">The history store of sessions and the event log.</param>
internal sealed class AdminCommands(ServerInstance server, ServerAdmin admin, HistoryStore history)
{
    private bool Online => server.State == ServerState.Online;

    /// <summary>
    /// Runs the command and returns its reply if it belongs to this group, otherwise null.
    /// </summary>
    /// <param name="cmd">The name of the command to handle.</param>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="ct">A token that cancels the operation.</param>
    /// <returns>
    /// The reply, or null when the command is not one of these.
    /// </returns>
    internal async Task<ControlResponse?> HandleAsync(string? cmd, string[] args, CancellationToken ct)
    {
        switch (cmd)
        {
            case "stats":
                return new StatsReply { Ok = true, Stats = await admin.StatsAsync(Online, ct).ConfigureAwait(false) };
            case "backups" when args.Length == 0:
                var bk = await admin.Backups.ListAsync(ct).ConfigureAwait(false);
                return new BackupsReply
                {
                    Ok = true,
                    Settings = bk.Settings,
                    Backups = [.. bk.Backups],
                    Last = bk.Last,
                    Problem = admin.Backups.Health.Problem,
                    CheckedAt = admin.Backups.Health.CheckedAt,
                    CheckOk = admin.Backups.Health.CheckedAt is null ? null : admin.Backups.Health.CheckOk,
                };
            case "backup-now" when args.Length == 0:
                return TextReply.Of(await admin.Backups.NowAsync(ct).ConfigureAwait(false));
            case "history":
                return new HistoryReply { Ok = true, History = history.Summary() };
            case "trend" when args.Length == 1:
                return history.Trend(args[0], server.Config.PowerWatts) is { } trend ? new TrendReply { Ok = true, Trend = trend } : new ControlResponse { Error = "range is day, week or month" };
            case "events":
                return new EventsReply { Ok = true, Events = history.Recent(args.Length > 0 && int.TryParse(args[0], out var n) ? Math.Clamp(n, 1, 5000) : 200) };
            case { } c when BackgroundChanges.Verbs.Contains(c):
                return TextReply.Of(admin.Background.Start(c, args));
            case { } c when ServerAdmin.Changes.Contains(c):
                return TextReply.Of(await admin.ChangeAsync(c, args, ct).ConfigureAwait(false));
            default:
                return null;
        }
    }
}
