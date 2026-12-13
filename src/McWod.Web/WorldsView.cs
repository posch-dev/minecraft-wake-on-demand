using McWod.App.Settings;
using McWod.Worlds.Admin;

namespace McWod.Web;

/// <summary>
/// Answers GET /api/worlds with the world list and what is locked right now.
/// </summary>
/// <param name="Worlds">The world directories on the server.</param>
/// <param name="Busy">The description of the running background change, like a delete, or null when none runs.</param>
/// <param name="Locks">A map from action (use, new, delete, pack-add, pack-swap) to the reason it is not possible; a missing entry means it is possible.</param>
/// <param name="Details">A map from world name to its hardcore setting, own values, datapacks and pack locks.</param>
internal sealed record WorldsView(WorldInfo[] Worlds, string? Busy, Dictionary<string, string> Locks, Dictionary<string, WorldDetail> Details);
