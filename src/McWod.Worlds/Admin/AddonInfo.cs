namespace McWod.Worlds.Admin;

/// <summary>
/// Describes one plugin or mod jar that sits in a world's plugins or mods folder, as the world list shows it.
/// </summary>
public sealed class AddonInfo
{
    /// <summary>
    /// Gets or sets the file name of the jar in the plugins or mods folder.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets how many bytes the jar file takes on the server PC.
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// Gets or sets the modrinth slug of the project, or the project id for a pulled-in dependency. Null means the jar is not from modrinth.
    /// </summary>
    public string? ModrinthSlug { get; set; }

    /// <summary>
    /// Gets or sets the project title on modrinth. Null means it is not known, because modrinth could not be asked or the jar is not from modrinth.
    /// </summary>
    public string? ModrinthName { get; set; }

    /// <summary>
    /// Gets or sets the installed modrinth version number. It is null when <see cref="ModrinthSlug"/> is null.
    /// </summary>
    public string? ModrinthVersion { get; set; }
}
