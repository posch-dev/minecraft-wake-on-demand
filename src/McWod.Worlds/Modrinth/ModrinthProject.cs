using System.Text.Json.Serialization;

namespace McWod.Worlds.Modrinth;

/// <summary>
/// Describes one entry of the projects reply, where every field may be missing.
/// </summary>
internal sealed record ModrinthProject
{
    /// <summary>
    /// Gets the project id, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    /// <summary>
    /// Gets the project slug, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("slug")]
    public string? Slug { get; init; }

    /// <summary>
    /// Gets the display title of the project, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("title")]
    public string? Title { get; init; }
}
