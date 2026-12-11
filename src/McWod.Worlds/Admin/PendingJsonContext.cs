using System.Text.Json.Serialization;

namespace McWod.Worlds.Admin;

/// <summary>
/// Provides the source-generated JSON serializer for gameplay.json, which NativeAOT needs.
/// </summary>
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class PendingJsonContext : JsonSerializerContext
{
}
