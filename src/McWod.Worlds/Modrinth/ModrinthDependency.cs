using System.Text.Json.Serialization;

namespace McWod.Worlds.Modrinth;

/// <summary>
/// Describes one dependency of a version, where every field may be missing.
/// </summary>
internal sealed record ModrinthDependency
{
    /// <summary>
    /// Gets the project id, which is not the slug, or null for a pinned file without a project.
    /// </summary>
    [JsonPropertyName("project_id")]
    public string? ProjectId { get; init; }

    /// <summary>
    /// Gets the kind of the dependency: required, optional, incompatible or embedded.
    /// </summary>
    [JsonPropertyName("dependency_type")]
    public string? DependencyType { get; init; }
}
