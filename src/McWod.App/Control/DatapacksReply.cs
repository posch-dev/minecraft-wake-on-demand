using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to datapacks of a world.
/// </summary>
public sealed class DatapacksReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the file packs, then the built-in ones.
    /// </summary>
    public DatapackInfo[] Datapacks { get; set; } = [];
}
