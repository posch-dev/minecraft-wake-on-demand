using System.Text.Json.Serialization;

namespace McWod.Minecraft.Server;

/// <summary>
/// Source-gen for the version cache file (AOT).
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(ServerVersion))]
public sealed partial class ServerVersionJsonContext : JsonSerializerContext
{
}
