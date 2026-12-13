using McWod.Core;
using McWod.Power.Server;
using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Handles the player commands: rcon, details, lists and list changes.
/// </summary>
/// <param name="server">The server instance, used for its version and state.</param>
/// <param name="players">The tracker of online players.</param>
/// <param name="admin">The wrapper admin.</param>
internal sealed class PlayerCommands(ServerInstance server, PlayerTracker players, ServerAdmin admin)
{
    private bool Online => server.State == ServerState.Online;

    private string? Version => server.Version?.Name;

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
            case "rcon" when args.Length > 0:
                return TextReply.Of(await admin.RconAsync(string.Join(' ', args), ct).ConfigureAwait(false));
            case "player-details" when args is [] or ["online"]:
                return new PlayerDetailsReply { Ok = true, Details = await admin.Players.DetailsAsync(players.Players, Online, args.Length == 1, Version, ct).ConfigureAwait(false) };
            case "player-lists" when args.Length == 0:
                var lists = await admin.Lists.AllAsync(Online, ct).ConfigureAwait(false);
                var enforced = await admin.Lists.WhitelistOnAsync(Online, ct).ConfigureAwait(false);
                return new PlayerListsReply { Ok = true, Names = lists.Names, Waiting = lists.Waiting, Reasons = lists.Reasons, WhitelistOn = enforced };
            case "whitelist" or "ops" or "bans" when args.Length > 0:
                return TextReply.Of(await admin.Lists.ChangeAsync(cmd, args, Online, ct).ConfigureAwait(false));
            default:
                return null;
        }
    }
}
