using System.Text.Json.Serialization;

namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// Player counts part of the status response.
/// </summary>
internal sealed class StatusPlayers
{
    /// <summary>
    /// Gets the player limit of the server.
    /// </summary>
    [JsonPropertyName("max")]
    public int Max { get; init; }

    /// <summary>
    /// Gets the number of players currently online.
    /// </summary>
    [JsonPropertyName("online")]
    public int Online { get; init; }
}
