using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using McWod.App.Commands;
using McWod.App.Control;
using McWod.App.Logging;
using McWod.App.Monitors;
using McWod.App.Settings;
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
using McWod.Power.Sleep;
using McWod.Remote.Backend;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using McWod.Worlds.Modrinth;
using Microsoft.Extensions.Logging;

namespace McWod.App.Watcher;

/// <summary>
/// Builds and wires every service, then serves the proxy until a stop signal arrives.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static partial class WatcherCommand
{
    /// <summary>
    /// Runs the watcher, which is the proxy on the listen port plus the background jobs, and returns the exit code.
    /// </summary>
    /// <param name="web">The launcher that starts the web UI.</param>
    /// <returns>
    /// The exit code, which is the restart code when the web UI asked for a restart.
    /// </returns>
    public static async Task<int> RunAsync(IWebLauncher web)
    {
        using var logs = new ConsoleLoggerFactory();
        var log = logs.CreateLogger("McWOD");
        using var stop = new CancellationTokenSource();
        using var term = StopOnSignals(stop);
        if (!await SetupModeAsync(ConfigPaths.ConfigTarget(), web, logs, log, stop.Token).ConfigureAwait(false)
            || await LoadConfigAsync(log).ConfigureAwait(false) is not var (path, cfg))
        {
            return stop.IsCancellationRequested ? 0 : 1;
        }

        ConfigFile.Source = "web";
        SettingsHistory.Failed += reason => LogHistoryFailed(log, reason);
        if (logs.UseConfig(cfg.Log) is { } logProblem)
        {
            await Console.Error.WriteLineAsync($"Warning: {logProblem}").ConfigureAwait(false);
        }

        var power = WatcherPower.Create(cfg, path, logs);
        var (ssh, server) = (power.Ssh, power.Server);
        using var iconHttp = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var handler = WatcherGate.Create(cfg, power, iconHttp, logs);

        if (await ListenAsync(cfg.Watcher).ConfigureAwait(false) is not { } listener)
        {
            return 1;
        }

        using var reloader = new ConfigReloader(path, cfg, log);
        reloader.Watch();
        using var hup = PosixSignalRegistration.Create(PosixSignal.SIGHUP, c =>
        {
            c.Cancel = true;
            reloader.Reload();
        });

        var sc = cfg.Servers[0];
        LogListening(log, cfg.Watcher.ListenAddress, cfg.Watcher.ListenPort, sc.Name, sc.Ip, sc.McPort);
        await server.RefreshAsync(stop.Token).ConfigureAwait(false);
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var background = new List<Task>();
        var (tracker, sleep) = WatcherPower.Start(power, logs, background, log, stop.Token);
        var dataDir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var history = WatcherNotify.History(cfg, dataDir, reloader, logs);
        var worlds = WatcherWorlds.Create(cfg, dataDir, power, tracker, sleep, history, http, logs);
        var worldIcon = WatcherGate.Wire(handler, cfg, path, dataDir, power, tracker, worlds);
        background.Add(BackgroundTask.RunAsync("motd-values", () => worlds.Motd.RunAsync(stop.Token), log));
        var restart = false;
        var control = WatcherControl.Start(cfg, path, dataDir, power, tracker, sleep, worlds, history, logs, () => restart = true, background, stop, log);
        var webLogin = WatcherWeb.Start(web, cfg, path, control, worlds, worldIcon, logs, background, log, stop.Token);

        DuckDnsUpdater? duck = null;
        if (cfg.DuckDns.Enabled)
        {
            duck = new DuckDnsUpdater(cfg.DuckDns, http, TimeProvider.System, new Logger<DuckDnsUpdater>(logs));
            background.Add(BackgroundTask.RunAsync("duckdns", () => duck.RunAsync(stop.Token), log));
        }

        using var hooksAbort = new CancellationTokenSource();
        var hooks = WatcherNotify.Start(cfg, dataDir, http, history, reloader, power, tracker, worlds.Admin, handler, webLogin, duck, logs, hooksAbort, background, log, stop.Token);
        WatcherUpdates.Start(cfg, path, dataDir, hooks, http, power, tracker, worlds.Admin, control, logs, background, log, stop.Token);

        await new ProxyListener(handler, new Logger<ProxyListener>(logs)).RunAsync(listener, stop.Token).ConfigureAwait(false);
        hooks.Notify(new WebhookEvent { Name = "mcwod_stopped", Time = DateTimeOffset.UtcNow });
        hooks.Complete();
        history.CloseOpen();

        // dead target must not hold up shutdown
        hooksAbort.CancelAfter(TimeSpan.FromSeconds(5));

        await Task.WhenAll(background).ConfigureAwait(false);
        listener.Stop();
        LogStopped(log);
        return restart ? Supervisor.RestartExitCode : 0;
    }

    // null after the error message when config is missing or broken
    private static async Task<(string Path, McWodConfig Cfg)?> LoadConfigAsync(ILogger log)
    {
        try
        {
            var path = ConfigLoader.FindPath();
            return (path, ConfigLoader.Load(path, log: log));
        }
        catch (ConfigException e)
        {
            await Console.Error.WriteLineAsync($"Config error: {e.Message}").ConfigureAwait(false);
            return null;
        }
    }

    private static async Task<TcpListener?> ListenAsync(WatcherConfig watcher)
    {
        var listener = new TcpListener(IPAddress.Parse(watcher.ListenAddress), watcher.ListenPort);
        try
        {
            listener.Start();
            return listener;
        }
        catch (SocketException e)
        {
            await Console.Error.WriteLineAsync($"Cannot listen on {watcher.ListenAddress}:{watcher.ListenPort}: {e.Message}").ConfigureAwait(false);
            return null;
        }
    }

    // ctrl-c and SIGTERM both stop cleanly
    private static PosixSignalRegistration StopOnSignals(CancellationTokenSource stop)
    {
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };
        return PosixSignalRegistration.Create(PosixSignal.SIGTERM, c =>
        {
            c.Cancel = true;
            stop.Cancel();
        });
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "McWOD listening on {Address}:{Port}, server {Server} at {Ip}:{McPort}")]
    private static partial void LogListening(ILogger logger, string address, int port, string server, string ip, int mcPort);

    [LoggerMessage(Level = LogLevel.Error, Message = "Setting saved, but not noted in the change history: {Reason}")]
    private static partial void LogHistoryFailed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "McWOD stopped")]
    private static partial void LogStopped(ILogger logger);
}
