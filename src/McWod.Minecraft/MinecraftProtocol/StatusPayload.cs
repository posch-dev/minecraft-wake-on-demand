using System.Text.Json;
using System.Text.Json.Serialization;

namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// Status response body, shape the server list wants.
/// </summary>
internal sealed class StatusPayload
{
    /// <summary>
    /// Gets the game version shown in the server list.
    /// </summary>
    [JsonPropertyName("version")]
    public StatusVersion Version { get; init; } = new();

    /// <summary>
    /// Gets the player counts shown in the server list.
    /// </summary>
    [JsonPropertyName("players")]
    public StatusPlayers Players { get; init; } = new();

    /// <summary>
    /// Gets MOTD, chat component passed through as is.
    /// </summary>
    [JsonPropertyName("description")]
    public JsonElement Description { get; init; }

    /// <summary>
    /// Gets the server icon as a data:image/png;base64 URI. Left out of the response when null.
    /// </summary>
    [JsonPropertyName("favicon")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Favicon { get; init; }
}
