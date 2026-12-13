using System.Net.Sockets;
using System.Runtime.InteropServices;
using McWod.App.Commands;
using McWod.App.Logging;
using McWod.App.Look;
using McWod.App.Monitors;
using McWod.App.Uninstall;
using McWod.App.Webhook;
using McWod.App.WebLogin;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Gate.Proxy;
using McWod.Host.DuckDns;
using McWod.Host.Update;
using McWod.Look;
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
/// Assembles the notify area: change history, webhook notifier and the monitors that raise events.
/// </summary>
internal static class WatcherNotify
{
    /// <summary>
    /// Creates the change history and keeps its level in step with the config.
    /// </summary>
    /// <param name="cfg">The loaded McWOD configuration.</param>
    /// <param name="dataDir">The data directory next to the config file.</param>
    /// <param name="reloader">The config reloader.</param>
    /// <param name="logs">The logger factory.</param>
    /// <returns>
    /// The change history store.
    /// </returns>
    internal static HistoryStore History(McWodConfig cfg, string dataDir, ConfigReloader reloader, ILoggerFactory logs)
    {
        var history = new HistoryStore(Path.Combine(dataDir, "history.json"), TimeProvider.System, new Logger<HistoryStore>(logs)) { MinLevel = cfg.Log.Level };
        reloader.Applied += c => history.MinLevel = c.Log.Level;
        return history;
    }

    /// <summary>
    /// Creates the webhook notifier, routes every event source to it and starts the monitors and webhook jobs.
    /// </summary>
    /// <param name="cfg">The loaded McWOD configuration.</param>
    /// <param name="dataDir">The data directory next to the config file.</param>
    /// <param name="http">The shared HTTP client.</param>
    /// <param name="history">The change history store.</param>
    /// <param name="reloader">The config reloader.</param>
    /// <param name="power">The server side parts.</param>
    /// <param name="tracker">The player tracker.</param>
    /// <param name="admin">The server admin.</param>
    /// <param name="handler">The proxy connection handler.</param>
    /// <param name="webLogin">The web login store.</param>
    /// <param name="duck">The DuckDNS updater, or null when DuckDNS is off.</param>
    /// <param name="logs">The logger factory.</param>
    /// <param name="hooksAbort">The abort token source of the webhook job.</param>
    /// <param name="background">The list that collects the started background jobs.</param>
    /// <param name="log">The logger for job failures.</param>
    /// <param name="stop">The stop token.</param>
    /// <returns>
    /// The webhook notifier that all event sources feed.
    /// </returns>
    internal static WebhookNotifier Start(McWodConfig cfg, string dataDir, HttpClient http, HistoryStore history, ConfigReloader reloader, PowerParts power, PlayerTracker tracker, ServerAdmin admin, ConnectionHandler handler, WebLoginStore webLogin, DuckDnsUpdater? duck, ILoggerFactory logs, CancellationTokenSource hooksAbort, List<Task> background, ILogger log, CancellationToken stop)
    {
        var hooks = new WebhookNotifier(cfg.Webhooks, http, TimeProvider.System, new Logger<WebhookNotifier>(logs));
        hooks.Raised += (_, e) => history.Record(e);
        reloader.Applied += c => hooks.Update(c.Webhooks);
        var glue = new WebhookHooks(hooks, power.Server, tracker, TimeProvider.System, new Logger<WebhookHooks>(logs), Path.Combine(dataDir, ".known-players"));
        handler.Notable += glue.Forward;
        admin.Notable += glue.Forward;
        power.Ssh.Notable += glue.Forward;
        reloader.Notable += glue.Forward;
        webLogin.Notable += glue.Forward;
        var backups = new BackupMonitor(admin.Backups, power.Server, tracker, TimeProvider.System, new Logger<BackupMonitor>(logs));
        background.Add(BackgroundTask.RunAsync("backup-monitor", () => backups.RunAsync(stop), log));
        var disk = new DiskMonitor(admin, power.Server, cfg.Servers[0].Disk, TimeProvider.System, new Logger<DiskMonitor>(logs));
        background.Add(BackgroundTask.RunAsync("disk-monitor", () => disk.RunAsync(stop), log));
        if (duck is not null)
        {
            duck.Notable += glue.Forward;
        }

        // own abort token: stop is already cancelled when the last event (mcwod_stopped) goes out
        background.Add(BackgroundTask.RunAsync("webhooks", () => hooks.RunAsync(hooksAbort.Token), log));
        background.Add(BackgroundTask.RunAsync("webhook-schedule", () => glue.RunScheduleAsync(stop), log));
        hooks.Notify(new WebhookEvent { Name = "mcwod_started", Time = DateTimeOffset.UtcNow, Version = AppVersion.Get() });
        return hooks;
    }
}
