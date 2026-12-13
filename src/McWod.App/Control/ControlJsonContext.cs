using System.Text.Json.Serialization;

namespace McWod.App.Control;

/// <summary>
/// Provides the source-generated JSON serialization for the control protocol, which keeps it compatible with ahead-of-time compilation.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ControlRequest))]
[JsonSerializable(typeof(ControlResponse))]
[JsonSerializable(typeof(StatusReply))]
[JsonSerializable(typeof(TextReply))]
[JsonSerializable(typeof(StatsReply))]
[JsonSerializable(typeof(WorldsReply))]
[JsonSerializable(typeof(BackupsReply))]
[JsonSerializable(typeof(PropsReply))]
[JsonSerializable(typeof(GameplayReply))]
[JsonSerializable(typeof(WorldSettingsReply))]
[JsonSerializable(typeof(PlayerListsReply))]
[JsonSerializable(typeof(DatapacksReply))]
[JsonSerializable(typeof(ModrinthReply))]
[JsonSerializable(typeof(AddonsReply))]
[JsonSerializable(typeof(DatapackUpdatesReply))]
[JsonSerializable(typeof(PlayerDetailsReply))]
[JsonSerializable(typeof(HistoryReply))]
[JsonSerializable(typeof(TrendReply))]
[JsonSerializable(typeof(EventsReply))]
[JsonSerializable(typeof(MotdVariablesReply))]
[JsonSerializable(typeof(UninstallReply))]
[JsonSerializable(typeof(ControlEvent))]
public sealed partial class ControlJsonContext : JsonSerializerContext
{
}
