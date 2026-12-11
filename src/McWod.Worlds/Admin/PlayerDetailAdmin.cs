using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Players;

namespace McWod.Worlds.Admin;

/// <summary>
/// Reads the locator bar colour and the ban reason per player. They are read while the server is online, and the last read copy is used while it sleeps.
/// </summary>
public sealed partial class PlayerDetailAdmin
{
    /// <summary>
    /// Gets the start of the gameplay.json keys that hold the facts about a player.
    /// </summary>
    internal const string PlayerPrefix = "player:";

    private static readonly string[] PlayerLists = ["whitelist", "ops", "bans"];

    private readonly AdminShell _shell;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerDetailAdmin"/> class. It runs its calls through the given shared wrapper access.
    /// </summary>
    /// <param name="shell">The shared wrapper access that runs the calls.</param>
    internal PlayerDetailAdmin(AdminShell shell) => _shell = shell;

    /// <summary>
    /// Returns the colour and ban reason for the players that the server or the lists know.
    /// </summary>
    /// <param name="online">The names of the players on the server now.</param>
    /// <param name="serverOnline">True when the server is online; otherwise, only the saved copy counts.</param>
    /// <param name="onlyOnline">True to return just the online players (dashboard) and skip reading the lists.</param>
    /// <param name="version">The server version name, or null when unknown; below 1.21.6 nobody can set a colour.</param>
    /// <param name="ct">The token that cancels the work.</param>
    /// <returns>
    /// One entry per known name; a failed read leaves the saved facts.
    /// </returns>
    public async Task<PlayerDetail[]> DetailsAsync(IReadOnlyCollection<string> online, bool serverOnline, bool onlyOnline, string? version, CancellationToken ct = default)
    {
        var known = _shell.Pending.All.Where(kv => kv.Key.StartsWith(PlayerPrefix, StringComparison.Ordinal))
            .ToDictionary(kv => kv.Key[PlayerPrefix.Length..], kv => PlayerKnown.Parse(kv.Value), StringComparer.OrdinalIgnoreCase);
        if (serverOnline)
        {
            await LearnAsync(known, online.Where(PlayerName.IsValid).ToList(), onlyOnline, LocatorColor.Supported(version), ct).ConfigureAwait(false);
        }

        return [.. known
            .Where(p => !onlyOnline || online.Contains(p.Key, StringComparer.OrdinalIgnoreCase))
            .Select(p => new PlayerDetail(p.Key, p.Value.Color, p.Value.Reason, p.Value.Uuid))];
    }

    /// <summary>
    /// Reads name, UUID and reason of each entry in a list file.
    /// </summary>
    /// <param name="json">The content of whitelist.json, ops.json or banned-players.json.</param>
    /// <returns>
    /// The entries, or an empty array when the content is unreadable.
    /// </returns>
    internal static (string Name, string? Uuid, string? Reason)[] ParseEntries(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return [.. doc.RootElement.EnumerateArray().Select(e => (Text(e, "name"), Text(e, "uuid"), Text(e, "reason"))).Where(e => e.Item1 is not null).Select(e => (e.Item1!, e.Item2, e.Item3))];
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return [];
        }
    }

    private static void Update(Dictionary<string, PlayerKnown> known, string name, Func<PlayerKnown, PlayerKnown> change) =>
        known[name] = change(known.GetValueOrDefault(name) ?? new PlayerKnown(null, null, null));

    private static string? Text(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    // "Gronkh (069a79f4-44e9-4726-a5be-fca90e38aaf5)"
    [GeneratedRegex(@"(\w{1,16}) \(([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\)", RegexOptions.CultureInvariant)]
    private static partial Regex UuidPair();

    // "Gronkh has the following entity data: 16711680"
    [GeneratedRegex(@"entity data: (-?\d+)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex EntityNumber();

    // each read may fail alone (ssh down, rcon not up, command unknown): what is saved stays
    private async Task LearnAsync(Dictionary<string, PlayerKnown> known, List<string> online, bool onlyOnline, bool colors, CancellationToken ct)
    {
        var before = known.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        if (!onlyOnline)
        {
            await ReadListFilesAsync(known, ct).ConfigureAwait(false);
        }

        await ReadOnlineUuidsAsync(known, ct).ConfigureAwait(false);
        if (colors)
        {
            foreach (var name in online)
            {
                await ReadCustomColorAsync(known, name, ct).ConfigureAwait(false);
            }
        }

        foreach (var (name, p) in known.Where(p => !before.TryGetValue(p.Key, out var old) || old != p.Value))
        {
            _shell.Pending.Set(PlayerPrefix + name, p.Pack());
        }
    }

    private async Task ReadListFilesAsync(Dictionary<string, PlayerKnown> known, CancellationToken ct)
    {
        foreach (var list in PlayerLists)
        {
            try
            {
                var entries = ParseEntries(await _shell.RunAsync(list, AdminShell.Short, ct).ConfigureAwait(false));
                foreach (var (name, uuid, reason) in entries)
                {
                    Update(known, name, p => p with { Uuid = uuid ?? p.Uuid, Reason = list == "bans" ? reason : p.Reason });
                }

                // reasons of players who are no longer banned go
                if (list == "bans")
                {
                    foreach (var name in known.Where(p => p.Value.Reason is not null && !entries.Any(e => e.Name.Equals(p.Key, StringComparison.OrdinalIgnoreCase))).Select(p => p.Key).ToList())
                    {
                        Update(known, name, p => p with { Reason = null });
                    }
                }
            }
            catch (BackendException)
            {
                // keeps the saved copy
            }
        }
    }

    // "list uuids": the plugin-proof prefix first, like the player poll
    private async Task ReadOnlineUuidsAsync(Dictionary<string, PlayerKnown> known, CancellationToken ct)
    {
        foreach (var command in new[] { "minecraft:list uuids", "list uuids" })
        {
            try
            {
                var found = UuidPair().Matches(await _shell.Backend.RconAsync(command, ct).ConfigureAwait(false));
                foreach (Match m in found)
                {
                    Update(known, m.Groups[1].Value, p => p with { Uuid = m.Groups[2].Value });
                }

                if (found.Count > 0)
                {
                    return;
                }
            }
            catch (BackendException)
            {
                // next one
            }
        }
    }

    // colour set with /waypoint modify lives in the locator_bar_icon data; no such data = default colour
    private async Task ReadCustomColorAsync(Dictionary<string, PlayerKnown> known, string name, CancellationToken ct)
    {
        try
        {
            var reply = await _shell.Backend.RconAsync($"data get entity {name} locator_bar_icon.color", ct).ConfigureAwait(false);
            var set = EntityNumber().Match(reply);
            Update(known, name, p => p with { Custom = set.Success ? LocatorColor.FromRgb(int.Parse(set.Groups[1].Value, CultureInfo.InvariantCulture)) : null });
        }
        catch (BackendException)
        {
            // keeps what was known
        }
    }
}
