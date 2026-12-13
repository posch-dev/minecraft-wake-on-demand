using System.Net.Sockets;
using System.Runtime.InteropServices;
using McWod.App.Commands;
using McWod.App.Control;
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
using McWod.Notify.Webhook;
using McWod.Power.Server;
using McWod.Power.Sleep;
using McWod.Remote.Backend;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using McWod.Worlds.Modrinth;
using Microsoft.Extensions.Logging;

namespace McWod.App.Watcher;

/// <summary>
/// Assembles the web area: the login store and the web UI job.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
internal static partial class WatcherWeb
{
    /// <summary>
    /// Creates the login store and starts the web UI as a background job.
    /// </summary>
    /// <param name="web">The launcher that starts the web UI.</param>
    /// <param name="cfg">The loaded McWOD configuration.</param>
    /// <param name="path">The path of the config file.</param>
    /// <param name="control">The control server that the web UI calls.</param>
    /// <param name="worlds">The world side parts.</param>
    /// <param name="worldIcon">The lookup of the world icon file, or null when there is none.</param>
    /// <param name="logs">The logger factory.</param>
    /// <param name="background">The list that collects the started background jobs.</param>
    /// <param name="log">The logger for job failures.</param>
    /// <param name="stop">The token that stops the web UI.</param>
    /// <returns>
    /// The login store of the web UI.
    /// </returns>
    internal static WebLoginStore Start(IWebLauncher web, McWodConfig cfg, string path, ControlServer control, WorldParts worlds, Func<string?> worldIcon, ConsoleLoggerFactory logs, List<Task> background, ILogger log, CancellationToken stop)
    {
        var webLogin = new WebLoginStore(WebLoginStore.PathNextTo(path), TimeProvider.System);
        background.Add(BackgroundTask.RunAsync("web", () => web.RunAsync(cfg.Web.Port, control.HandleAsync, control.EventsAsync, control.ConsoleEventsAsync, cfg, path, AppVersion.Get(), logs, webLogin, worlds.Admin.Backups.DownloadAsync, stop, worldIcon, new LookStore(worlds.Look)), log));
        if (WebLoginStore.LockedOut(cfg.Web, webLogin.HasPassword))
        {
            LogNoPassword(log);
        }

        return webLogin;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Web login is on but no password is set, nobody can sign in. Run: mcwod web-password")]
    private static partial void LogNoPassword(ILogger logger);
}
