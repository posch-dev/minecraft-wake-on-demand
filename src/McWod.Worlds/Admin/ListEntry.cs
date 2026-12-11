using System.Text.Json;

namespace McWod.Worlds.Admin;

/// <summary>
/// Describes one player in whitelist.json, ops.json or banned-players.json.
/// </summary>
/// <param name="Name">The player name, or the UUID when the file has no name.</param>
/// <param name="Uuid">The UUID of the player, or null when only the server can look it up.</param>
/// <param name="Reason">The reason of the ban.</param>
/// <param name="Raw">The entry as it is in the file, so that nothing gets lost when it is written back.</param>
internal sealed record ListEntry(string Name, string? Uuid, string? Reason, JsonElement Raw);
