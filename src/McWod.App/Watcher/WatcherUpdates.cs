using System.Net.Sockets;
using System.Runtime.InteropServices;
using McWod.App.Commands;
using McWod.App.Control;
using McWod.App.Look;
using McWod.App.Monitors;
using McWod.App.Uninstall;
using McWod.App.WebLogin;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Host.DuckDns;
using McWod.Host.Install;
using McWod.Host.Update;
using McWod.Look.Items;
using McWod.Minecraft.Server;
using McWod.Notify.History;
using McWod.Notify.Webhook;
using McWod.Power.Server;
using McWod.Remote.Backend;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging;

namespace McWod.App.Watcher;

/// <summary>
/// Assembles the update area: the update watch and its idle check.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
internal static class WatcherUpdates
{
    /// <summary>
    /// Creates the update watch, hands it to the control server and starts it as a background job.
    /// </summary>
    /// <param name="cfg">The loaded McWOD configuration.</param>
    /// <param name="path">The path of the config file.</param>
    /// <param name="dataDir">The data directory next to the config file.</param>
    /// <param name="hooks">The webhook notifier.</param>
    /// <param name="http">The shared HTTP client.</param>
    /// <param name="power">The server side parts.</param>
    /// <param name="tracker">The player tracker.</param>
    /// <param name="admin">The server admin.</param>
    /// <param name="control">The control server.</param>
    /// <param name="logs">The logger factory.</param>
    /// <param name="background">The list that collects the started background jobs.</param>
    /// <param name="log">The logger for job failures.</param>
    /// <param name="stop">The stop token.</param>
    internal static void Start(McWodConfig cfg, string path, string dataDir, WebhookNotifier hooks, HttpClient http, PowerParts power, PlayerTracker tracker, ServerAdmin admin, ControlServer control, ILoggerFactory logs, List<Task> background, ILogger log, CancellationToken stop)
    {
        if (Updater.RecordVersion(Path.Combine(dataDir, ".mcwod-version"), AppVersion.Get()))
        {
            hooks.Notify(new WebhookEvent { Name = "updated", Time = DateTimeOffset.UtcNow, Version = AppVersion.Get() });
        }

        var server = power.Server;
        var updater = new Updater(http, new SystemHost(), cfg.Update.Repo, AppVersion.Get());
        var idle = () => server.State is ServerState.Asleep or ServerState.Online && tracker.Players.Count == 0 && !admin.Backups.IsRunning && admin.Background.Busy is null && !server.Restoring && !server.Uninstalling;
        var updates = new UpdateWatch(updater, DeviceCleanup.Real(path), dataDir, AppVersion.Get(), () => cfg.Update.Auto, idle, hooks.Notify, TimeProvider.System, new Logger<UpdateWatch>(logs));
        control.Updates = updates;
        background.Add(BackgroundTask.RunAsync("update-watch", () => updates.RunAsync(stop), log));
    }
}
