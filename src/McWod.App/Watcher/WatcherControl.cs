using System.Net.Sockets;
using System.Runtime.InteropServices;
using McWod.App.Commands;
using McWod.App.Control;
using McWod.App.Look;
using McWod.App.Monitors;
using McWod.App.Settings;
using McWod.App.Uninstall;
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
/// Assembles the control area: the control socket server with the uninstall flow and the restart hook.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
internal static class WatcherControl
{
    /// <summary>
    /// Creates the control server and starts it as a background job.
    /// </summary>
    /// <param name="cfg">The loaded McWOD configuration.</param>
    /// <param name="path">The path of the config file.</param>
    /// <param name="dataDir">The data directory next to the config file.</param>
    /// <param name="power">The server side parts.</param>
    /// <param name="tracker">The player tracker.</param>
    /// <param name="sleep">The auto sleep job.</param>
    /// <param name="worlds">The world side parts.</param>
    /// <param name="history">The change history store.</param>
    /// <param name="logs">The logger factory.</param>
    /// <param name="onRestart">The callback invoked when the web UI asked for a restart, before the stop.</param>
    /// <param name="background">The list that collects the started background jobs.</param>
    /// <param name="stop">The stop source, cancelled shortly after a restart request.</param>
    /// <param name="log">The logger for job failures.</param>
    /// <returns>
    /// The started control server.
    /// </returns>
    internal static ControlServer Start(McWodConfig cfg, string path, string dataDir, PowerParts power, PlayerTracker tracker, AutoSleep sleep, WorldParts worlds, HistoryStore history, ILoggerFactory logs, Action onRestart, List<Task> background, CancellationTokenSource stop, ILogger log)
    {
        var control = new ControlServer(power.Server, tracker, sleep, worlds.Admin, history, new Logger<ControlServer>(logs))
        {
            MotdValues = worlds.Motd.Values,
            Uninstall = new UninstallFlow(power.Server, worlds.Admin, DeviceCleanup.Real(path), new UninstallMark(dataDir, cfg.Servers[0]), TimeProvider.System),
        };
        if (Supervisor.Present(Environment.GetEnvironmentVariable, File.Exists))
        {
            control.RestartMcwod = () =>
            {
                onRestart();
                _ = Task.Delay(300, CancellationToken.None).ContinueWith(_ => stop.Cancel(), TaskScheduler.Default);
            };
        }

        background.Add(BackgroundTask.RunAsync("control", () => control.RunAsync(ControlServer.SocketPath(cfg.Control.Socket), stop.Token), log));
        return control;
    }
}
