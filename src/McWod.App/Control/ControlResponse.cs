using System.Text.Json.Serialization;

namespace McWod.App.Control;

/// <summary>
/// Base frame of every reply line, saying whether the command worked and why not. Each command sends back a subclass, and the "type" field on the wire tells which.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(StatusReply), "status")]
[JsonDerivedType(typeof(TextReply), "text")]
[JsonDerivedType(typeof(StatsReply), "stats")]
[JsonDerivedType(typeof(WorldsReply), "worlds")]
[JsonDerivedType(typeof(BackupsReply), "backups")]
[JsonDerivedType(typeof(PropsReply), "props")]
[JsonDerivedType(typeof(GameplayReply), "gameplay")]
[JsonDerivedType(typeof(WorldSettingsReply), "world_settings")]
[JsonDerivedType(typeof(PlayerListsReply), "player_lists")]
[JsonDerivedType(typeof(DatapacksReply), "datapacks")]
[JsonDerivedType(typeof(ModrinthReply), "modrinth")]
[JsonDerivedType(typeof(AddonsReply), "addons")]
[JsonDerivedType(typeof(DatapackUpdatesReply), "datapack_updates")]
[JsonDerivedType(typeof(PlayerDetailsReply), "player_details")]
[JsonDerivedType(typeof(HistoryReply), "history")]
[JsonDerivedType(typeof(TrendReply), "trend")]
[JsonDerivedType(typeof(EventsReply), "events")]
[JsonDerivedType(typeof(MotdVariablesReply), "motd_variables")]
[JsonDerivedType(typeof(UninstallReply), "uninstall")]
public class ControlResponse
{
    /// <summary>
    /// Gets or sets a value indicating whether the command worked.
    /// </summary>
    [JsonPropertyOrder(-2)]
    public bool Ok { get; set; }

    /// <summary>
    /// Gets or sets the reason for the failure when the command did not work.
    /// </summary>
    [JsonPropertyOrder(-1)]
    public string? Error { get; set; }
}
