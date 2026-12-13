using McWod.App.Check;
using McWod.App.Logging;
using McWod.Core.Config;
using McWod.Host.Install;

namespace McWod.App.Commands;

/// <summary>
/// Implements the <c>mcwod check</c> command.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static class CheckCommand
{
    /// <summary>
    /// Runs the setup check, prints each line as it comes in and returns the exit code.
    /// </summary>
    /// <param name="fix">True when --fix was given.</param>
    /// <returns>
    /// A task with the exit code, where 1 means a problem was found.
    /// </returns>
    public static async Task<int> RunAsync(bool fix)
    {
        McWodConfig cfg;
        try
        {
            var path = ConfigLoader.FindPath(installed: ConfigPaths.InstalledConfig);
            var sys = new SystemHost();
            if (path == ConfigPaths.InstalledConfig && sys.IsRoot)
            {
                // the SSH key and known_hosts are in the home of the service user, and new files have to belong to it
                string[] asService = ["-u", Installer.User, "--", "env", "HOME=" + Installer.StateDir, "MCWOD_CONFIG=" + path, Installer.Binary, "check"];
                return sys.Run("runuser", fix ? [.. asService, "--fix"] : asService);
            }

            cfg = ConfigLoader.Load(path);
            Console.WriteLine($"McWOD check, config {Path.GetFullPath(path)}");
        }
        catch (ConfigException e)
        {
            Console.WriteLine($"Config\n  FAIL  {e.Message}");
            return 1;
        }

        using var logs = new ConsoleLoggerFactory();
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var check = SetupCheck.Real(cfg, http, logs, fix, Print);
        var fails = await check.RunAsync().ConfigureAwait(false);
        Console.WriteLine(fails == 0 ? "\nNo problems found." : $"\n{fails} problem(s) found.");
        return fails == 0 ? 0 : 1;
    }

    private static void Print(CheckLine l)
    {
        switch (l.Level)
        {
            case CheckLevel.Section:
                Console.WriteLine($"\n{l.Text}");
                break;
            case CheckLevel.Hint:
                Console.WriteLine($"        {l.Text}");
                break;
            default:
                Console.WriteLine($"  {l.Level.ToString().ToUpperInvariant(),-5} {l.Text}");
                break;
        }
    }
}
