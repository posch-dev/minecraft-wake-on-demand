using McWod.Core;
using McWod.Power.Server;
using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Handles the world commands: list, item, props, gameplay, settings, build, restore, select and create.
/// </summary>
/// <param name="server">The server instance, used for its version, state and restores.</param>
/// <param name="admin">The wrapper admin.</param>
internal sealed class WorldCommands(ServerInstance server, ServerAdmin admin)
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
            case "worlds":
                var w = await admin.WorldsAsync(ct).ConfigureAwait(false);
                return new WorldsReply { Ok = true, Worlds = [.. w.Worlds], Backups = [.. w.Backups] };
            case "world-item" when args.Length == 2:
                return TextReply.Of(await admin.ChooseItemAsync(args[0], args[1], ct).ConfigureAwait(false));
            case "props":
                return new PropsReply { Ok = true, Props = await admin.PropsAsync(ct).ConfigureAwait(false) };
            case "gameplay" when args.Length <= 1:
                var (values, pending) = await admin.Gameplay.ReadAsync(Version, Online, args.Length == 1 ? args[0] : null, ct).ConfigureAwait(false);
                return new GameplayReply { Ok = true, Values = values, Pending = pending };
            case "gameplay-set" when args.Length is 2 or 3:
            case "props-set" when args.Length == 2 && Gameplay.WorldKeys.Contains(args[0]):
                return TextReply.Of(await admin.Gameplay.SetAsync(args[0], args[1], Version, Online, args.Length == 3 ? args[2] : null, ct).ConfigureAwait(false));
            case "gameplay-reset" when args.Length == 2:
                return TextReply.Of(await admin.Gameplay.ResetAsync(args[0], args[1], Version, Online, ct).ConfigureAwait(false));
            case "world-settings" when args.Length == 0:
                var (current, all, defaults, own) = await admin.Gameplay.WorldsAsync(Version, ct).ConfigureAwait(false);
                var builds = (await admin.Gameplay.BuildsAsync(Version, ct).ConfigureAwait(false)).ToDictionary(b => b.Key, b => new Dictionary<string, string> { ["version"] = b.Value.Version, ["type"] = b.Value.Type });
                return new WorldSettingsReply { Ok = true, Current = current, Worlds = all, Defaults = defaults, Own = own, Builds = builds };
            case "world-build" when args.Length == 3:
                return TextReply.Of(await admin.Gameplay.SetBuildAsync(args[0], args[1], args[2], Version, ct).ConfigureAwait(false));
            case "world-hash":
                return await admin.Datapacks.WorldHashAsync(ct).ConfigureAwait(false) is { } hash ? TextReply.Of(hash) : new ControlResponse { Error = "no level.dat yet" };
            case "world-restore" or "world-restore-auto":
                return TextReply.Of(await server.RestoreAsync(() => admin.ChangeAsync(cmd, args, ct), ct).ConfigureAwait(false));
            case "world-select":
                return TextReply.Of(await server.RestoreAsync(() => admin.Gameplay.SelectAsync(args, Version, ct), ct).ConfigureAwait(false));
            case "world-rename" when args.Length == 2:
                return TextReply.Of(await server.RestoreAsync(() => RenameAsync(args[0], args[1], ct), ct).ConfigureAwait(false));
            case "world-create":
                var (created, symbol) = NewWorld.SplitItem(args);
                if (symbol is not null && created.Length > 0)
                {
                    admin.Items.Check(created[0], symbol);
                }

                var made = await server.RestoreAsync(() => admin.Gameplay.CreateAsync(created, Version, ct), ct).ConfigureAwait(false);
                return TextReply.Of(symbol is null ? made : made + ", " + await admin.ChooseItemAsync(created[0], symbol, ct).ConfigureAwait(false));
            default:
                return null;
        }
    }

    // a script from before 1.0.1 cannot rename, else it would stay old until the next start
    private async Task<string> RenameAsync(string world, string name, CancellationToken ct)
    {
        if (admin.Wrapper is { } wrapper)
        {
            await wrapper.RunAsync(ct).ConfigureAwait(false);
        }

        return await admin.Gameplay.RenameAsync(world, name, Version, ct).ConfigureAwait(false);
    }
}
