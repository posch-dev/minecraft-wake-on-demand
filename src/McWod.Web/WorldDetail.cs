using McWod.App.Settings;
using McWod.Worlds.Admin;

namespace McWod.Web;

/// <summary>
/// Represents what one world adds to the list.
/// </summary>
/// <param name="Hardcore">True when the world has its own hardcore setting; otherwise, false.</param>
/// <param name="Own">The world's own setting values; the rest follow the default.</param>
/// <param name="Packs">The datapacks of the world.</param>
/// <param name="Locks">A map from pack-add and pack-swap to the reason the action is not possible; a missing entry means it is possible.</param>
internal sealed record WorldDetail(bool Hardcore, Dictionary<string, string> Own, DatapackInfo[] Packs, Dictionary<string, string> Locks);
