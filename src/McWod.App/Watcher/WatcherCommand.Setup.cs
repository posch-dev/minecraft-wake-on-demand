using McWod.App.Commands;
using McWod.App.Logging;
using McWod.App.WebLogin;
using McWod.Core;
using McWod.Core.Config;
using Microsoft.Extensions.Logging;

namespace McWod.App.Watcher;

/// <summary>
/// Runs the setup mode of the service, which serves only the setup page until a config is written.
/// </summary>
public static partial class WatcherCommand
{
    // no config or mcwod setup: only the setup page until a config is written; false = stopped meanwhile
    private static async Task<bool> SetupModeAsync(string config, IWebLauncher launcher, ConsoleLoggerFactory logs, ILogger log, CancellationToken ct)
    {
        var setup = new WebSetupStore(WebSetupStore.PathNextTo(config));
        if (!setup.Active(config))
        {
            return true;
        }

        var port = setup.Read()?.Port ?? new WebConfig().Port;
        LogSetupMode(log, config, port);
        using var web = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var host = BackgroundTask.RunAsync("web-setup", () => launcher.RunSetupAsync(port, ConfigPaths.ExistingWeb(config).LocalOnly(), config, setup, logs, web.Token), log);
        try
        {
            while (setup.Active(config))
            {
                await Task.Delay(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // stopped during setup
        }

        await web.CancelAsync().ConfigureAwait(false);
        await host.ConfigureAwait(false);
        if (ct.IsCancellationRequested)
        {
            return false;
        }

        setup.End();
        LogSetupDone(log);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Setup mode for {Config}: setup page on port {Port}, link and token with: mcwod setup")]
    private static partial void LogSetupMode(ILogger logger, string config, int port);

    [LoggerMessage(Level = LogLevel.Information, Message = "Config written, setup mode ends")]
    private static partial void LogSetupDone(ILogger logger);
}
