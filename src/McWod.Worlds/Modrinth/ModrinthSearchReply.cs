using System.Text.Json.Serialization;

namespace McWod.Worlds.Modrinth;

/// <summary>
/// Describes the reply of the modrinth search call, of which only the hit list is read.
/// </summary>
internal sealed record ModrinthSearchReply
{
    /// <summary>
    /// Gets the hits, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("hits")]
    public List<ModrinthSearchHit>? Hits { get; init; }
}
