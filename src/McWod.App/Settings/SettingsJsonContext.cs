using System.Text.Json.Serialization;

namespace McWod.App.Settings;

/// <summary>
/// Source-generated JSON serialization context for settings-history.jsonl, used for ahead-of-time compilation.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SettingChange))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext
{
}
