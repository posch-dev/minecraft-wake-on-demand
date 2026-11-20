using System.Text.Json.Serialization;

namespace McWod.Notify.Webhook;

/// <summary>
/// Represents the Discord body with one embed and no pings.
/// </summary>
/// <param name="AllowedMentions">Empty parse list, so player names or text never ping anyone.</param>
/// <param name="Embeds">Embeds of the message, always exactly one.</param>
internal sealed record DiscordMessage(
    [property: JsonPropertyName("allowed_mentions")] DiscordMentions AllowedMentions,
    [property: JsonPropertyName("embeds")] DiscordEmbed[] Embeds);
