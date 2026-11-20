using System.Text.Json.Serialization;

namespace McWod.Notify.Webhook;

/// <summary>
/// One Discord embed: colored title line with a timestamp and footer.
/// </summary>
/// <param name="Title">Message text, cut to 250 chars (Discord title limit).</param>
/// <param name="Color">RGB value as a single integer.</param>
/// <param name="Timestamp">ISO 8601 UTC.</param>
/// <param name="Footer">Small text line shown under the title.</param>
internal sealed record DiscordEmbed(
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("color")] int Color,
    [property: JsonPropertyName("timestamp")] string Timestamp,
    [property: JsonPropertyName("footer")] DiscordFooter Footer);
