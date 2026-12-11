using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Describes one datapack of a world as the pack list shows it.
/// </summary>
public sealed class DatapackInfo
{
    /// <summary>
    /// Gets or sets the file name in the datapacks folder, such as a.zip, or the id for a built-in pack, such as vanilla.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets how many bytes the pack takes on the server PC. It is 0 for a built-in pack.
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the pack is switched on. Null means this is not known yet, because the file is new and the server never saw it.
    /// </summary>
    public bool? Enabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the pack comes with the game or a plugin instead of being a file in the datapacks folder, so it cannot be removed.
    /// </summary>
    public bool Builtin { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether no list and no level.dat knows the file yet, so that the game switches it on at the next start.
    /// </summary>
    public bool New { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the on or off state is only saved for the next start and not applied yet.
    /// </summary>
    public bool Pending { get; set; }

    /// <summary>
    /// Gets or sets the modrinth slug when the pack was added from modrinth, otherwise null.
    /// </summary>
    public string? ModrinthSlug { get; set; }

    /// <summary>
    /// Gets or sets the installed modrinth version number. It is null when <see cref="ModrinthSlug"/> is null.
    /// </summary>
    public string? ModrinthVersion { get; set; }
}
