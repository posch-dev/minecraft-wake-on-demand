using System.Text.Json.Serialization;

namespace McWod.Worlds.Modrinth;

/// <summary>
/// Describes one hit of the search reply, where every field may be missing.
/// </summary>
internal sealed record ModrinthSearchHit
{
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

    /// <summary>
    /// Gets how often the project was downloaded in total, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("downloads")]
    public long? Downloads { get; init; }

    /// <summary>
    /// Gets the short description of the project, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary>
    /// Gets the name of the project's author, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("author")]
    public string? Author { get; init; }

    /// <summary>
    /// Gets the address of the project icon, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("icon_url")]
    public string? IconUrl { get; init; }
}
