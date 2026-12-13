using System.Net.Sockets;
using System.Runtime.InteropServices;
using McWod.App.Commands;
using McWod.App.Control;
using McWod.App.Logging;
using McWod.App.Look;
using McWod.App.Monitors;
using McWod.App.Settings;
using McWod.App.Uninstall;
using McWod.App.Webhook;
using McWod.App.WebLogin;
using McWod.Core;
using McWod.Core.Config;
using McWod.Gate.Proxy;
using McWod.Host.Install;
using McWod.Host.Update;
using McWod.Look;
using McWod.Look.Items;
using McWod.Notify.History;
using McWod.Notify.Webhook;
using McWod.Power.Server;
using McWod.Remote.Backend;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging;

namespace McWod.App.Watcher;

/// <summary>
/// Assembles the gate area: the proxy connection handler and everything it asks of the other areas.
/// </summary>
internal static class WatcherGate
{
    /// <summary>
    /// Creates the connection handler with the default icon.
    /// </summary>
    /// <param name="cfg">The loaded McWOD configuration.</param>
    /// <param name="power">The server side parts.</param>
    /// <param name="iconHttp">The HTTP client used for the icon download.</param>
    /// <param name="logs">The logger factory.</param>
    /// <returns>
    /// The connection handler, not yet wired to the world side.
    /// </returns>
    internal static ConnectionHandler Create(McWodConfig cfg, PowerParts power, HttpClient iconHttp, ILoggerFactory logs)
    {
        var defaultIcon = new DefaultIcon(iconHttp, Path.Combine(Path.GetDirectoryName(power.VersionCache)!, DefaultIcon.FileName), new Logger<DefaultIcon>(logs));
        _ = defaultIcon.CachedPath;
        return new ConnectionHandler(cfg.Watcher, cfg.DuckDns, cfg.Transfer, new ServerRouter(power.Server), TimeProvider.System, new Logger<ConnectionHandler>(logs), defaultIcon);
    }

    /// <summary>
    /// Links the handler to the tracker, MOTD values, world look and transfer state.
    /// </summary>
    /// <param name="handler">The proxy connection handler to wire up.</param>
    /// <param name="cfg">The loaded McWOD configuration.</param>
    /// <param name="path">The path of the config file.</param>
    /// <param name="dataDir">The data directory next to the config file.</param>
    /// <param name="power">The server side parts.</param>
    /// <param name="tracker">The player tracker.</param>
    /// <param name="worlds">The world side parts.</param>
    /// <returns>
    /// The lookup of the world icon file, which the web UI shares.
    /// </returns>
    internal static Func<string?> Wire(ConnectionHandler handler, McWodConfig cfg, string path, string dataDir, PowerParts power, PlayerTracker tracker, WorldParts worlds)
    {
        var (server, admin, motd, pending) = (power.Server, worlds.Admin, worlds.Motd, worlds.Pending);
        handler.LoginForwarded = tracker.NoteLogin;
        handler.LoginEnded = tracker.PollSoon;
        handler.MotdValues = motd.Values;
        handler.OnlineMode = motd.OnlineModeAsync;
        handler.ProxyProtocol = () => admin.ProxyProtocol;
        power.Net.ProxyProtocol = () => admin.ProxyProtocol;
        handler.TransferWaits = () => TransferWait.Waits(path);
        handler.TransferOn = () => motd.KnownWorld is { } played && admin.Gameplay.Transfers(played, server.Version?.Name);
        admin.Gameplay.TransferReady = () => ConfigLoader.Load(path).Transfer.Host.Length > 0;
        admin.Gameplay.TransferTurnedOn = () => TransferWait.Set(path);
        if (cfg.Transfer.OldEnabled is { } oldTransfer)
        {
            pending.Set(Gameplay.TransferLegacy, oldTransfer ? "true" : "false");
            ConfigFile.Update(path, c => c.Transfer.OldEnabled = null);
        }

        server.StateChanged += (_, e) =>
        {
            if (e.Current != ServerState.Online)
            {
                TransferWait.Clear(path);
            }
        };
        Func<string?> worldIcon = () => motd.KnownWorld is { } world && admin.Items.ItemOf(world) is { } item ? ItemTextures.Cached(dataDir, item) : null;
        handler.WorldIconFile = worldIcon;
        handler.WorldOwn = id => motd.KnownWorld is { } w ? worlds.Look.Own(w, id) : null;
        return worldIcon;
    }
}
