using McWod.Minecraft.Server;

namespace McWod.App.Worlds;

/// <summary>
/// Provides game version lists for the web by delegating to the version cache.
/// </summary>
/// <param name="inner">The version lists this class wraps.</param>
public sealed class VersionLists(GameVersions inner)
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VersionLists"/> class. It keeps the lists in the data folder.
    /// </summary>
    /// <param name="http">The HTTP client for the version sources.</param>
    /// <param name="time">The clock, or null to use the system clock.</param>
    /// <param name="dir">The data folder, or null to keep the lists in memory only.</param>
    public VersionLists(HttpClient http, TimeProvider? time = null, string? dir = null)
        : this(new GameVersions(http, time, dir))
    {
    }

    /// <summary>
    /// Reads a version number from a name, or returns null if there is none.
    /// </summary>
    /// <param name="name">The version name, such as 1.21.4.</param>
    /// <returns>
    /// The parsed version, or null when the name is not a version.
    /// </returns>
    public static Version? Parse(string? name) => GameVersions.ParseVersion(name);

    /// <summary>
    /// Returns the versions of a server type.
    /// </summary>
    /// <param name="type">The server type in capitals.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with the versions, newest first.
    /// </returns>
    public Task<IReadOnlyList<string>> ListAsync(string type, CancellationToken ct = default) => inner.ListAsync(type, ct);

    /// <summary>
    /// Checks that a version exists for a server type and returns the reason if it does not, else null.
    /// </summary>
    /// <param name="type">The server type in capitals.</param>
    /// <param name="version">The version name.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with the reason the version is refused, or null when it is fine.
    /// </returns>
    public Task<string?> RefuseAsync(string type, string version, CancellationToken ct = default) => inner.RefuseAsync(type, version, ct);
}
