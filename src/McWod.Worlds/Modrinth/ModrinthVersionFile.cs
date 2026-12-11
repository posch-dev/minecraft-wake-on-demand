using System.Text.Json.Serialization;

namespace McWod.Worlds.Modrinth;

/// <summary>
/// Describes one file of a version, where every field may be missing.
/// </summary>
internal sealed record ModrinthVersionFile
{
    /// <summary>
    /// Gets the hashes of the file by algorithm name, where the sha512 value may be lower or upper case. Null means the field is missing.
    /// </summary>
    [JsonPropertyName("hashes")]
    public Dictionary<string, string>? Hashes { get; init; }

    /// <summary>
    /// Gets the download address, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("url")]
    public string? Url { get; init; }

    /// <summary>
    /// Gets the file name, or null when the field is missing.
    /// </summary>
    [JsonPropertyName("filename")]
    public string? FileName { get; init; }

    /// <summary>
    /// Gets a value indicating whether this is the main file of the version. Null means the field is missing.
    /// </summary>
    [JsonPropertyName("primary")]
    public bool? Primary { get; init; }
}
