using McWod.Core.Config;
using McWod.Host.Install;
using McWod.Host.Update;

namespace McWod.App.Commands;

/// <summary>
/// Implements the <c>mcwod update</c> command.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static class UpdateCommand
{
    /// <summary>
    /// Updates mcwod from the release source named in the config, or the default one if there is none, and returns the exit code.
    /// </summary>
    /// <returns>
    /// A task with the exit code, where 1 means not updated.
    /// </returns>
    public static async Task<int> RunAsync()
    {
        // sudo drops MCWOD_CONFIG, so also the installed one
        var cfg = ConfigPaths.TryConfig() ?? ConfigPaths.TryConfig(ConfigPaths.InstalledConfig);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var updater = new Updater(http, new SystemHost(), cfg?.Update.Repo ?? new UpdateConfig().Repo, AppVersion.Get());
        return await updater.UpdateAsync(Console.WriteLine, CancellationToken.None).ConfigureAwait(false) ? 0 : 1;
    }
}
