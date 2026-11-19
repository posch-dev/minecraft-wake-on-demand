using System.Text.Json.Serialization;

namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// Version part of the status response.
/// </summary>
internal sealed class StatusVersion
{
    /// <summary>
    /// Gets the display name of the game version, for example 1.21.4.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets protocol number, client greys out the entry on mismatch.
    /// </summary>
    [JsonPropertyName("protocol")]
    public int Protocol { get; init; }
}
