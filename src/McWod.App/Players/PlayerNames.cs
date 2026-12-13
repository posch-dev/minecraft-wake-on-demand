using McWod.Notify.History;
using McWod.Players;

namespace McWod.App.Players;

/// <summary>
/// Provides player lists for the web, so that it does not reach into McWod.Players.
/// </summary>
public static class PlayerNames
{
    /// <summary>
    /// Merges the lists into one entry per name, with online players first.
    /// </summary>
    /// <param name="online">The names of the players on the server now.</param>
    /// <param name="history">The all-time player totals.</param>
    /// <param name="others">More names to list, or null for none.</param>
    /// <returns>
    /// The sorted player entries.
    /// </returns>
    public static IReadOnlyList<PlayerEntry> Merge(IEnumerable<string> online, IEnumerable<PlayerTotal> history, IEnumerable<string>? others = null) =>
        PlayerRoster.Merge(online, [], [], [], history, others);

    /// <summary>
    /// Returns whether a UUID belongs to a Mojang account, so that a head is worth asking for.
    /// </summary>
    /// <param name="uuid">The UUID, with or without dashes.</param>
    /// <returns>
    /// True when the UUID belongs to an account; otherwise, false.
    /// </returns>
    public static bool IsAccount(string? uuid) => PlayerHeads.IsAccount(uuid);
}
