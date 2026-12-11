using System.Text.Json.Serialization;

namespace McWod.Worlds.Modrinth;

/// <summary>
/// Provides the source-generated JSON serializer for modrinth answers, which NativeAOT needs. Unknown fields are skipped.
/// </summary>
[JsonSerializable(typeof(ModrinthSearchReply))]
[JsonSerializable(typeof(List<ModrinthVersion>))]
[JsonSerializable(typeof(List<ModrinthProject>))]
[JsonSerializable(typeof(Dictionary<string, ModrinthVersion>))]
internal sealed partial class ModrinthJsonContext : JsonSerializerContext
{
}
