namespace McWod.Worlds.Admin;

/// <summary>
/// Holds the update state of a datapack that came from modrinth: which version is installed and which is newer.
/// </summary>
public sealed class DatapackUpdate
{
    /// <summary>
    /// Gets or sets the pack file that has a newer version waiting on modrinth.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the modrinth project the pack was installed from.
    /// </summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the version number of the pack as it is installed now.
    /// </summary>
    public string Current { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the newest version number for this server version. It is empty when none was found or modrinth failed.
    /// </summary>
    public string Latest { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether a different, newer version exists.
    /// </summary>
    public bool Available { get; set; }
}
