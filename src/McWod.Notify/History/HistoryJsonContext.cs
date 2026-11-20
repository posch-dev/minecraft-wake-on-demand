using System.Text.Json.Serialization;

namespace McWod.Notify.History;

/// <summary>
/// Source-generated JSON serializer for history.json (AOT), snake_case names, unset values left out.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(HistoryData))]
internal sealed partial class HistoryJsonContext : JsonSerializerContext
{
}
