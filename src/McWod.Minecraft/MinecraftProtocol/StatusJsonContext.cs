using System.Text.Json.Serialization;

namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// Source-gen context, no reflection (trim/AOT).
/// </summary>
[JsonSerializable(typeof(StatusPayload))]
internal sealed partial class StatusJsonContext : JsonSerializerContext
{
}
