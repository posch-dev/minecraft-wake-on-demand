using McWod.App.Commands;
using McWod.App.Watcher;

namespace McWod;

/// <summary>
/// Entry point that picks the command from the arguments and hands over to the app.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var cmd = args.Length > 0 ? args[0] : string.Empty;
        switch (cmd)
        {
            case "version" or "--version":
                await Console.Out.WriteLineAsync("McWOD " + AppVersion.Get()).ConfigureAwait(false);
                return 0;
            case "help" or "--help" or "-h":
                await Console.Out.WriteLineAsync(HelpText.Text).ConfigureAwait(false);
                return 0;
            case "setup":
                return await SetupCommand.RunAsync(args).ConfigureAwait(false);
            case "check":
                return await CheckCommand.RunAsync(args.Contains("--fix")).ConfigureAwait(false);
            case "status" or "wake" or "stop" or "sleep":
                return await ControlCommand.RunAsync(cmd).ConfigureAwait(false);
            case "install":
                return InstallCommand.Run(args.Contains("--setup-follows"));
            case "uninstall":
                return await UninstallCommand.RunAsync().ConfigureAwait(false);
            case "update":
                return await UpdateCommand.RunAsync().ConfigureAwait(false);
            case "web-password":
                return await WebPasswordCommand.RunAsync().ConfigureAwait(false);
            case "run":
                return await WatcherCommand.RunAsync(new WebLauncher()).ConfigureAwait(false);
            case "":
                return await OverviewCommand.RunAsync().ConfigureAwait(false);
            default:
                await Console.Error.WriteLineAsync($"Unknown command \"{cmd}\".\n\n{HelpText.Text}").ConfigureAwait(false);
                return 2;
        }
    }
}
