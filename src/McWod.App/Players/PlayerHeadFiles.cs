using McWod.Players;
using Microsoft.Extensions.Logging;

namespace McWod.App.Players;

/// <summary>
/// Provides player head PNGs for the web, so that it does not reach into McWod.Players.
/// </summary>
public sealed class PlayerHeadFiles
{
    private readonly PlayerHeads heads;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerHeadFiles"/> class. It caches the heads in the data directory next to config.yml.
    /// </summary>
    /// <param name="http">The HTTP client with a short timeout.</param>
    /// <param name="configPath">The path of config.yml; the cache lives in its folder.</param>
    /// <param name="time">The clock used by the head cache.</param>
    /// <param name="log">The logger for this class.</param>
    public PlayerHeadFiles(HttpClient http, string configPath, TimeProvider time, ILogger log) =>
        heads = new PlayerHeads(http, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configPath))!, PlayerHeads.FolderName), time, log);

    /// <summary>
    /// Returns the cached head file of a player, or null if there is none.
    /// </summary>
    /// <param name="uuid">The UUID of the player.</param>
    /// <param name="ct">The token that stops the wait.</param>
    /// <returns>
    /// The path of the PNG file, or null when there is no head.
    /// </returns>
    public Task<string?> FileAsync(string? uuid, CancellationToken ct = default) => heads.FileAsync(uuid, ct);
}
