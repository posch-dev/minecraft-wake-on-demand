using McWod.Core;
using McWod.Look;
using McWod.Look.Items;
using McWod.Minecraft.Server;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.App.Look;

/// <summary>
/// Loads the Mojang files setup needs (item pictures, default icon, version list). A miss is no error, since they load later.
/// </summary>
public static class MojangFiles
{
    /// <summary>
    /// Loads the files that are not there yet and returns a result text.
    /// </summary>
    /// <param name="dataDir">The data folder.</param>
    /// <param name="http">The HTTP client for Mojang, which needs a long timeout for the jar.</param>
    /// <param name="ct">The token that stops the download.</param>
    /// <returns>
    /// A task with the result text for the page.
    /// </returns>
    public static async Task<string> LoadAsync(string dataDir, HttpClient http, CancellationToken ct)
    {
        var log = NullLogger.Instance;
        var failed = new List<string>();
        if (!ItemTextures.IsLoaded(dataDir) && !await new ItemTextures(http, dataDir, log).FetchAsync(ct).ConfigureAwait(false))
        {
            failed.Add("item pictures");
        }

        var icon = Path.Combine(dataDir, DefaultIcon.FileName);
        if (!File.Exists(icon) && !await new DefaultIcon(http, icon, log).FetchAsync(ct).ConfigureAwait(false))
        {
            failed.Add("server icon");
        }

        try
        {
            await new GameVersions(http, null, dataDir).ListAsync("VANILLA", ct).ConfigureAwait(false);
        }
        catch (BackendException)
        {
            failed.Add("version list");
        }

        return failed.Count == 0
            ? "Loaded the files from Mojang."
            : $"Could not load {string.Join(", ", failed)} from Mojang. Setup goes on, McWOD loads them later.";
    }
}
