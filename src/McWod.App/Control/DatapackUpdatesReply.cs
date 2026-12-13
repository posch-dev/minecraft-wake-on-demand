using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to datapack-updates with the newer Modrinth versions.
/// </summary>
public sealed class DatapackUpdatesReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the updates, one per Modrinth pack.
    /// </summary>
    public DatapackUpdate[] Updates { get; set; } = [];
}
