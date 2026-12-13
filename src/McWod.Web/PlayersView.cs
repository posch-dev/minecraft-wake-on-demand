using McWod.App.Control;
using McWod.App.Players;
using McWod.Core.Config;
using McWod.Notify.History;
using McWod.Players;

namespace McWod.Web;

/// <summary>
/// Answers GET /api/players with everybody McWOD knows by name, online first, with the rights on the server.
/// </summary>
/// <param name="Players">The roster sorted for the Players page; empty while the lists cannot be read.</param>
/// <param name="WhitelistOn">True when the whitelist is on, false when off, or null when it was never read.</param>
/// <param name="WakeListed">True when somebody is on the wake list, so only those may wake the server; otherwise, false.</param>
/// <param name="RconLock">The reason kick is off, or null when it is possible.</param>
/// <param name="ReadError">The reason the lists could not be read, or null when they were read.</param>
internal sealed record PlayersView(PlayerRow[] Players, bool? WhitelistOn, bool WakeListed, string? RconLock, string? ReadError)
{
    /// <summary>
    /// Merges the lists, the history and the details into player rows.
    /// </summary>
    /// <param name="lists">The whitelist, ops and bans.</param>
    /// <param name="online">The names of the players on the server now.</param>
    /// <param name="history">The all-time play totals.</param>
    /// <param name="details">The colour and UUID per name.</param>
    /// <param name="server">The server config holding the wake lists.</param>
    /// <returns>
    /// The player rows.
    /// </returns>
    public static PlayerRow[] Rows(PlayerListsReply lists, IEnumerable<string> online, IEnumerable<PlayerTotal> history, IEnumerable<PlayerDetail> details, ServerConfig server)
    {
        var by = details.GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var reasons = new Dictionary<string, string>(lists.Reasons, StringComparer.OrdinalIgnoreCase);

        var anywhere = lists.Names.Values.SelectMany(n => n).Concat(server.WakeList).Concat(server.WakeBlacklist);
        return [.. PlayerNames.Merge(online, history, anywhere).Select(e =>
        {
            var d = by.GetValueOrDefault(e.Name);
            var ban = Right(lists, "bans", e.Name);
            return new PlayerRow(
                e.Name,
                e.Online,
                Right(lists, "whitelist", e.Name),
                Right(lists, "ops", e.Name),
                ban,
                Has(server.WakeBlacklist, e.Name) ? false : Has(server.WakeList, e.Name) ? true : null,
                ban.On ? reasons.GetValueOrDefault(e.Name) ?? d?.Reason : null,
                PlayerNames.IsAccount(d?.Uuid) ? d!.Uuid : null,
                d?.Color,
                e.Total?.LastSeen,
                e.Total?.Seconds ?? 0,
                e.Total?.Sessions ?? 0);
        })];
    }

    /// <summary>
    /// Returns whether the name is in the list, ignoring case.
    /// </summary>
    /// <param name="names">The list of names to search.</param>
    /// <param name="name">The player name to look for.</param>
    /// <returns>
    /// True when the list contains the name, ignoring case; otherwise, false.
    /// </returns>
    internal static bool Has(IEnumerable<string> names, string name) => names.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static PlayerRight Right(PlayerListsReply lists, string list, string name) =>
        new(Has(lists.Names.GetValueOrDefault(list, []), name), lists.Waiting.GetValueOrDefault(list, []).Any(n => n[1..].Equals(name, StringComparison.OrdinalIgnoreCase)));
}
