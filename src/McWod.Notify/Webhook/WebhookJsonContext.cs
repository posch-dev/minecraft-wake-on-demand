using System.Text.Json.Serialization;

namespace McWod.Notify.Webhook;

/// <summary>
/// Provides source-generated JSON serialization for the Discord and JSON bodies (AOT) and leaves unset fields out.
/// </summary>
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(DiscordMessage))]
[JsonSerializable(typeof(WebhookBody))]
internal sealed partial class WebhookJsonContext : JsonSerializerContext
{
}
