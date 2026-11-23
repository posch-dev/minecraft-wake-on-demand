using McWod.Notify.History;

namespace McWod.Players;

/// <summary>
/// Merges the server lists, the online players and the history into one list of names.
/// </summary>
public static class PlayerRoster
{
    /// <summary>
    /// Builds one entry per name, ignoring case, and sorts online players first, then by last seen, then by name.
    /// </summary>
    /// <param name="online">The names of the players on the server now.</param>
    /// <param name="whitelist">The names from whitelist.json.</param>
    /// <param name="ops">The names from ops.json.</param>
    /// <param name="bans">The names from banned-players.json.</param>
    /// <param name="history">The all-time play totals per player.</param>
    /// <param name="others">Further names to list, such as those from the wake lists.</param>
    /// <returns>
    /// The merged entries in display order.
    /// </returns>
    public static IReadOnlyList<PlayerEntry> Merge(IEnumerable<string> online, IEnumerable<string> whitelist, IEnumerable<string> ops, IEnumerable<string> bans, IEnumerable<PlayerTotal> history, IEnumerable<string>? others = null)
    {
        var totals = new Dictionary<string, PlayerTotal>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in history)
        {
            totals.TryAdd(t.Name, t);
        }

        // spelling from the history first, else from the first list that has the name
        var spelled = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in totals.Values.Select(t => t.Name).Concat(online).Concat(whitelist).Concat(ops).Concat(bans).Concat(others ?? []))
        {
            spelled.TryAdd(name, name);
        }

        var on = online.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var white = whitelist.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var op = ops.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var banned = bans.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. spelled.Values
            .Select(n => new PlayerEntry(n, on.Contains(n), white.Contains(n), op.Contains(n), banned.Contains(n), totals.GetValueOrDefault(n)))
            .OrderByDescending(e => e.Online)
            .ThenByDescending(e => e.Total?.LastSeen)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)];
    }
}
