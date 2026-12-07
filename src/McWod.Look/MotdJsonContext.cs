using System.Text.Json.Serialization;

namespace McWod.Look;

/// <summary>
/// Provides the source-generated JSON metadata for the file with the last MOTD values (AOT).
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(MotdMemory))]
internal sealed partial class MotdJsonContext : JsonSerializerContext
{
}
