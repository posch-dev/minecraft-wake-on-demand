using McWod.Look.Items;

namespace McWod.Worlds.Admin;

/// <summary>
/// Describes one world folder in the server data folder.
/// </summary>
public sealed class WorldInfo
{
    /// <summary>
    /// Gets or sets the world folder name, which is also the value of level-name when this world is selected.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets how many bytes the world folder takes on the server PC.
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// Gets or sets when level.dat was last written, which is when the world was last played.
    /// </summary>
    public DateTimeOffset Modified { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this is the world the server loads.
    /// </summary>
    public bool Selected { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the world was made by world-create and not started yet, so that it has no level.dat and its size and date mean nothing.
    /// </summary>
    public bool IsNew { get; set; }

    /// <summary>
    /// Gets or sets the symbol of the world as the id of a <see cref="WorldItem"/>. Null means every item is taken.
    /// </summary>
    public string? Item { get; set; }
}
