using System.Net.Sockets;
using System.Runtime.InteropServices;
using McWod.App.Commands;
using McWod.App.Logging;
using McWod.App.Look;
using McWod.App.Settings;
using McWod.App.Uninstall;
using McWod.App.Webhook;
using McWod.App.WebLogin;
using McWod.Core;
using McWod.Core.Config;
using McWod.Gate.Proxy;
using McWod.Host.DuckDns;
using McWod.Host.Install;
using McWod.Host.Update;
using McWod.Look;
using McWod.Look.Items;
using McWod.Minecraft.Server;
using McWod.Notify.History;
using McWod.Power.Server;
using McWod.Power.Sleep;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using McWod.Worlds.Modrinth;
using Microsoft.Extensions.Logging;

namespace McWod.App.Watcher;

/// <summary>
/// Assembles the worlds area: server admin, pending gameplay, MOTD values and the world look.
/// </summary>
internal static partial class WatcherWorlds
{
    /// <summary>
    /// Creates the world side services and links them to the server and auto sleep, none of them started.
    /// </summary>
    /// <param name="cfg">The loaded McWOD configuration.</param>
    /// <param name="dataDir">The data directory next to the config file.</param>
    /// <param name="power">The server side parts.</param>
    /// <param name="tracker">The player tracker.</param>
    /// <param name="sleep">The auto sleep job.</param>
    /// <param name="history">The change history store.</param>
    /// <param name="http">The shared HTTP client.</param>
    /// <param name="logs">The logger factory.</param>
    /// <returns>
    /// The world side services.
    /// </returns>
    internal static WorldParts Create(McWodConfig cfg, string dataDir, PowerParts power, PlayerTracker tracker, AutoSleep sleep, HistoryStore history, HttpClient http, ILoggerFactory logs)
    {
        var (ssh, backend, server) = (power.Ssh, power.Backend, power.Server);
        var pending = new PendingGameplay(Path.Combine(dataDir, "gameplay.json"));
        var admin = new ServerAdmin(ssh, backend, pending, new ModrinthClient(http, AppVersion.Get(), cfg.Update.Repo), versions: new GameVersions(http, null, dataDir));
        admin.Wrapper = new WrapperSync(ssh, AppVersion.Get(), new Logger<WrapperSync>(logs));
        server.HasWorld = () => admin.HasWorld;
        server.NoWorldSeen = admin.MarkNoWorld;
        admin.Items.Usable = () => ItemTextures.Usable(dataDir);
        sleep.AfterStop = admin.Backups.AfterStopAsync;
        var motd = new MotdSource(server, tracker, admin, history, Path.Combine(dataDir, "motd-values.json"), TimeProvider.System, new Logger<MotdSource>(logs));
        admin.Warn = m => LogAdminWarning(new Logger<ServerAdmin>(logs), m);
        return new WorldParts(admin, pending, motd, new WorldLook(pending));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Reason}")]
    private static partial void LogAdminWarning(ILogger logger, string reason);
}
