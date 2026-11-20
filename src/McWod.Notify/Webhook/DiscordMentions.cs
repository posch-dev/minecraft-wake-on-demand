using System.Text.Json.Serialization;

namespace McWod.Notify.Webhook;

/// <summary>
/// Represents the Discord allowed_mentions object.
/// </summary>
/// <param name="Parse">Mention kinds Discord may ping.</param>
internal sealed record DiscordMentions([property: JsonPropertyName("parse")] string[] Parse);
