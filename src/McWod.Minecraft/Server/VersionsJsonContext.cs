using System.Text.Json.Serialization;

namespace McWod.Minecraft.Server;

/// <summary>
/// Source-gen for game-versions.json (AOT).
/// </summary>
[JsonSerializable(typeof(Dictionary<string, VersionList>))]
internal sealed partial class VersionsJsonContext : JsonSerializerContext
{
}
