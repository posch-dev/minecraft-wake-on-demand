using McWod.Worlds.Admin;

namespace McWod.Web;

/// <summary>
/// Answers GET /api/worlds/packs with the datapacks of one world.
/// </summary>
/// <param name="Packs">The file packs, followed by the built-in ones.</param>
/// <param name="Updates">The Modrinth packs with their newest version; empty when there are none.</param>
/// <param name="Notes">The row text per pack name (see <see cref="DatapackNote"/>), where a missing pack has nothing to say.</param>
internal sealed record PacksView(DatapackInfo[] Packs, DatapackUpdate[] Updates, Dictionary<string, string> Notes);
