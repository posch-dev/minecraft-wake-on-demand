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
using McWod.Worlds.Modrinth;
using Microsoft.Extensions.Logging;

namespace McWod.App.Watcher;

/// <summary>
/// Assembles the power area: the server instance and the jobs that watch its players and put it to sleep.
/// </summary>
internal static class WatcherPower
{
    /// <summary>
    /// Creates the remote access, backend, network and server instance, none of them started.
    /// </summary>
    /// <param name="cfg">The loaded McWOD configuration.</param>
    /// <param name="path">The path of the config file.</param>
    /// <param name="logs">The logger factory.</param>
    /// <returns>
    /// The remote access, backend, network and server instance.
    /// </returns>
    internal static PowerParts Create(McWodConfig cfg, string path, ILoggerFactory logs)
    {
        var sc = cfg.Servers[0];
        var ssh = new SshNetRunner(sc.Ssh, sc.Ip, new Logger<SshNetRunner>(logs));
        var versionCache = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, ".server-version.json");
        var backend = new DockerBackend(ssh, log: new Logger<DockerBackend>(logs));
        var net = new ServerNetwork(sc);
        var server = new ServerInstance(sc, backend, net, TimeProvider.System, new Logger<ServerInstance>(logs), versionCache, Path.Combine(Path.GetDirectoryName(versionCache)!, ".wake-suspended"));
        return new PowerParts(ssh, backend, net, server, versionCache);
    }

    /// <summary>
    /// Creates the player tracker and auto sleep and starts both as background jobs.
    /// </summary>
    /// <param name="power">The server side parts.</param>
    /// <param name="logs">The logger factory.</param>
    /// <param name="background">The list that collects the started background jobs.</param>
    /// <param name="log">The logger for job failures.</param>
    /// <param name="stop">The stop token.</param>
    /// <returns>
    /// The started player tracker and auto sleep.
    /// </returns>
    internal static (PlayerTracker Tracker, AutoSleep Sleep) Start(PowerParts power, ILoggerFactory logs, List<Task> background, ILogger log, CancellationToken stop)
    {
        var tracker = new PlayerTracker(power.Server, power.Backend, TimeProvider.System, new Logger<PlayerTracker>(logs));
        var autoSleep = new AutoSleep(power.Server, power.Backend, tracker, TimeProvider.System, new Logger<AutoSleep>(logs));
        background.Add(BackgroundTask.RunAsync("tracker", () => tracker.RunAsync(stop), log));
        background.Add(BackgroundTask.RunAsync("auto-sleep", () => autoSleep.RunAsync(stop), log));
        return (tracker, autoSleep);
    }
}
