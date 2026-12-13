using McWod.Core;
using McWod.Power.Server;
using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Handles the datapack, Modrinth and addon commands.
/// </summary>
/// <param name="server">The server instance, used for its version and state.</param>
/// <param name="admin">The wrapper admin.</param>
internal sealed class PackCommands(ServerInstance server, ServerAdmin admin)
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
            case "datapacks" when args.Length <= 1:
                return new DatapacksReply { Ok = true, Datapacks = [.. await admin.Datapacks.ListAsync(args.Length == 1 ? args[0] : null, Online, ct).ConfigureAwait(false)] };
            case "datapack-enable" or "datapack-disable" when args.Length == 2:
                return TextReply.Of(await admin.Datapacks.SetAsync(args[0], args[1], cmd == "datapack-enable", Online, ct).ConfigureAwait(false));
            case "datapack-add" when args.Length == 3:
                return TextReply.Of(await admin.Datapacks.AddAsync(args[0], args[1], args[2], ct).ConfigureAwait(false));
            case "modrinth-browse" when args.Length >= 3 && int.TryParse(args[2], out var offset):
                return new ModrinthReply { Ok = true, Hits = [.. await admin.Modrinth.BrowseAsync(string.Join(' ', args.Skip(3)), Version, args[0], args[1] == "-" ? null : args[1], offset, ct).ConfigureAwait(false)] };
            case "datapack-upload" when args.Length == 3 && DatapackUpload.IsParked(args[2]):
                await using (var zip = File.OpenRead(args[2]))
                {
                    return TextReply.Of(await admin.Datapacks.UploadAsync(args[0], args[1], zip, ct).ConfigureAwait(false));
                }

            case "datapack-modrinth" when args.Length == 2:
                return TextReply.Of(await admin.Modrinth.AddAsync(args[0], args[1], Version, ct).ConfigureAwait(false));
            case "datapack-update" when args.Length == 2:
                return TextReply.Of(await admin.Modrinth.UpdateAsync(args[0], args[1], Version, ct).ConfigureAwait(false));
            case "datapack-updates" when args.Length <= 1:
                return new DatapackUpdatesReply { Ok = true, Updates = [.. await admin.Modrinth.UpdatesAsync(args.Length == 1 ? args[0] : null, Version, ct).ConfigureAwait(false)] };
            case "addon-browse" when args.Length >= 4 && int.TryParse(args[3], out var addonOffset):
                return new ModrinthReply { Ok = true, Hits = [.. await admin.Modrinth.BrowseAddonsAsync(string.Join(' ', args.Skip(4)), args[0], Version, args[1], args[2] == "-" ? null : args[2], addonOffset, ct).ConfigureAwait(false)] };
            case "addons" when args.Length == 1:
                return new AddonsReply { Ok = true, Addons = [.. await admin.Modrinth.AddonsAsync(args[0], Version, ct).ConfigureAwait(false)] };
            case "addon-add" when args.Length == 2:
                return TextReply.Of(await admin.Modrinth.AddAddonAsync(args[0], args[1], Version, ct).ConfigureAwait(false));
            case "addon-plan" when args.Length == 2:
                return TextReply.Of(string.Join('\n', await admin.Modrinth.AddonPlanAsync(args[0], args[1], Version, ct).ConfigureAwait(false)));
            case "addon-remove" when args.Length == 2:
                return TextReply.Of(await admin.Modrinth.RemoveAddonAsync(args[0], args[1], Version, ct).ConfigureAwait(false));
            case "addon-breaking" when args.Length is 2 or 3:
                return new AddonsReply { Ok = true, Addons = [.. await admin.Modrinth.BreakingAsync(args[0], args[1], args.Length == 3 ? args[2] : null, Version, ct).ConfigureAwait(false)] };
            case "datapack-remove" when args.Length == 2:
                return TextReply.Of(await admin.Datapacks.RemoveAsync(args[0], args[1], ct).ConfigureAwait(false));
            default:
                return null;
        }
    }
}
