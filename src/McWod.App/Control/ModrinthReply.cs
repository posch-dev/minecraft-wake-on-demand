using McWod.Worlds.Modrinth;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to modrinth-browse with the matching hits.
/// </summary>
public sealed class ModrinthReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the matching datapacks.
    /// </summary>
    public ModrinthHit[] Hits { get; set; } = [];
}
