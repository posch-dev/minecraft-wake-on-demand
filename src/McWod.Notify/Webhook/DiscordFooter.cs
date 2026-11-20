using System.Text.Json.Serialization;

namespace McWod.Notify.Webhook;

/// <summary>
/// Footer of a Discord embed.
/// </summary>
/// <param name="Text">Text shown in the footer.</param>
internal sealed record DiscordFooter([property: JsonPropertyName("text")] string Text);
