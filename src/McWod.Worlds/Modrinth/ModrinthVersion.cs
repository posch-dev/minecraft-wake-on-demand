using System.Text.Json.Serialization;

namespace McWod.Worlds.Modrinth;

/// <summary>
/// Describes one entry of the version list of a project, where every field may be missing.
/// </summary>
internal sealed record ModrinthVersion
{
    /// <summary>
    /// Gets the version id, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    /// <summary>
    /// Gets the id of the project the version belongs to, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("project_id")]
    public string? ProjectId { get; init; }

    /// <summary>
    /// Gets the version label, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("version_number")]
    public string? VersionNumber { get; init; }

    /// <summary>
    /// Gets the kind of the version: release, beta or alpha. Null means the field is missing.
    /// </summary>
    [JsonPropertyName("version_type")]
    public string? VersionType { get; init; }

    /// <summary>
    /// Gets the other projects the version needs or merely suggests, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("dependencies")]
    public List<ModrinthDependency>? Dependencies { get; init; }

    /// <summary>
    /// Gets the files of the version, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("files")]
    public List<ModrinthVersionFile>? Files { get; init; }
}
