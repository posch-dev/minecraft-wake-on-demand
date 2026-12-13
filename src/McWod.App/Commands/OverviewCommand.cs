using System.Net.Sockets;
using McWod.App.Control;
using McWod.App.Invite;
using McWod.Core.Config;
using McWod.Host.Install;

namespace McWod.App.Commands;

/// <summary>
/// Implements plain <c>mcwod</c> without arguments.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static class OverviewCommand
{
    /// <summary>
    /// Prints the service state, the server state, the web addresses and what to do next.
    /// </summary>
    /// <returns>
    /// A task with the exit code, where 0 means the overview was shown.
    /// </returns>
    public static async Task<int> RunAsync()
    {
        var (cfg, state, error) = LoadForOverview();
        StatusReply? status = null;
        if (cfg is not null)
        {
            try
            {
                status = await ControlClient.SendAsync(ControlServer.ClientSocketPath(cfg.Control.Socket), "status", TimeSpan.FromSeconds(6)).ConfigureAwait(false) as StatusReply;
            }
            catch (IOException e) when (e.InnerException is SocketException { SocketErrorCode: SocketError.AccessDenied })
            {
                state = OverviewConfig.Unreadable;
            }
            catch (IOException)
            {
                // not running
            }
        }

        var web = cfg?.Web ?? new WebConfig();
        var container = File.Exists("/.dockerenv") || File.Exists("/run/.containerenv");
        Console.Write(Overview.Text(state, status, web.Port, web.LocalOnly(), LanAddress.FindAll(), error, container));
        return 0;
    }

    // File.Exists is false inside the 0700 state dir for other users, so the installed config is probed by reading
    private static (McWodConfig? Config, OverviewConfig State, string? Error) LoadForOverview()
    {
        string?[] candidates = [Environment.GetEnvironmentVariable("MCWOD_CONFIG"), Path.Combine(Directory.GetCurrentDirectory(), "config.yml"), Path.Combine(AppContext.BaseDirectory, "config.yml"), ConfigPaths.InstalledConfig];
        foreach (var path in candidates)
        {
            if (string.IsNullOrEmpty(path))
            {
                continue;
            }

            try
            {
                return (ConfigLoader.Load(path), OverviewConfig.Ok, null);
            }
            catch (ConfigException e) when (File.Exists(path))
            {
                return (null, OverviewConfig.Broken, e.Message);
            }
            catch (UnauthorizedAccessException)
            {
                return (null, OverviewConfig.Unreadable, null);
            }
            catch (ConfigException) when (path == ConfigPaths.InstalledConfig)
            {
                return (null, Overview.WhenNoConfigFound(File.Exists(Installer.ServiceFile), Environment.IsPrivilegedProcess), null);
            }
            catch (ConfigException)
            {
                // missing, next candidate
            }
        }

        return (null, OverviewConfig.Missing, null);
    }
}
