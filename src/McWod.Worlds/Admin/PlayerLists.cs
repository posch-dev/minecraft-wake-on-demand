namespace McWod.Worlds.Admin;

/// <summary>
/// Keeps whitelist, ops and bans of the whole server in gameplay.json, with the names that should be on a list, the names in the server's file, the players as JSON and the changes made before the first read.
/// </summary>
/// <remarks>
/// Keys: names:list holds the names that should be on the list, known:list the names in the server's file, entries:list those players as JSON, and list:list/name a change made before the first read.
/// </remarks>
/// <param name="store">The saved state in gameplay.json.</param>
internal sealed class PlayerLists(PendingGameplay store)
{
    private const string WaitingPrefix = "list:";
    private const string OpLevel = "op-permission-level";
    private const string WorldKey = "known:world";

    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    /// <summary>
    /// Gets the names of the three lists, which are whitelist, ops and bans.
    /// </summary>
    public static IReadOnlyList<string> All { get; } = ["whitelist", "ops", "bans"];

    /// <summary>
    /// Gets the world that was selected when the server was last read, empty when it was never read. Its op level counts for the ops file.
    /// </summary>
    public string Current => Get(WorldKey) ?? string.Empty;

    /// <summary>
    /// Notes the selected world as the server has it.
    /// </summary>
    /// <param name="store">The saved state in gameplay.json.</param>
    /// <param name="current">The directory name of the selected world.</param>
    public static void See(PendingGameplay store, string current) => store.Set(WorldKey, current);

    /// <summary>
    /// Drops a deleted world with everything saved for it.
    /// </summary>
    /// <param name="store">The saved state in gameplay.json.</param>
    /// <param name="world">The directory name of the world to drop.</param>
    public static void Delete(PendingGameplay store, string world)
    {
        new WorldLook(store).DeleteFiles(world);
        store.RemoveWorld(world);
    }

    /// <summary>
    /// Moves a renamed world with everything saved for it.
    /// </summary>
    /// <param name="store">The saved state in gameplay.json.</param>
    /// <param name="world">The directory name of the world until now.</param>
    /// <param name="name">The new directory name.</param>
    public static void Rename(PendingGameplay store, string world, string name)
    {
        new WorldLook(store).MoveFiles(world, name);
        store.RenameWorld(world, name);
        if (store.All.GetValueOrDefault(WorldKey) == world)
        {
            See(store, name);
        }
    }

    /// <summary>
    /// Tells whether the list was read once, now or by an older McWOD.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <returns>
    /// True when the list was read and can be shown; otherwise, false.
    /// </returns>
    public bool Ready(string list)
    {
        if (Get(NamesKey(list)) is null && Get(KnownKey(list)) is { } copy)
        {
            Begin(list, Split(copy));
        }

        return Get(NamesKey(list)) is not null;
    }

    /// <summary>
    /// Returns who is on the list.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <returns>
    /// The player names as the server writes them.
    /// </returns>
    public string[] Effective(string list)
    {
        var entries = Entries(list);
        return [.. Split(Get(NamesKey(list))).Select(n => entries.GetValueOrDefault(n)?.Name ?? n)];
    }

    /// <summary>
    /// Returns the changes that the server's file does not have yet.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <returns>
    /// The player names, each with true when the player is to be added and false when to be removed.
    /// </returns>
    public (string Name, bool Add)[] Waiting(string list)
    {
        if (!Ready(list))
        {
            return [.. WaitingKeys(list).Select(k => (k.Name, k.Value.StartsWith("add", StringComparison.Ordinal)))];
        }

        var (want, known) = (Effective(list), Split(Get(KnownKey(list))));
        return [.. want.Except(known, Names).Select(n => (Name: n, Add: true)).Concat(known.Except(want, Names).Select(n => (Name: n, Add: false))).OrderBy(c => c.Name, Names)];
    }

    /// <summary>
    /// Tells whether the file is still as it was last read.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <param name="file">The players that the server's file holds.</param>
    /// <returns>
    /// True when the file is unchanged since it was last read; otherwise, false, which means it was changed in the game or by hand, or never read.
    /// </returns>
    public bool Fits(string list, ListEntry[] file) => Ready(list) && Split(Get(KnownKey(list))).ToHashSet(Names).SetEquals(file.Select(e => e.Name));

    /// <summary>
    /// Takes over a list file. The first read becomes the list, and later what changed in the game since the last read is kept.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <param name="file">The players that the server's file holds.</param>
    public void Take(string list, ListEntry[] file)
    {
        string[] now = [.. file.Select(e => e.Name).Distinct(Names)];
        if (!Ready(list))
        {
            Begin(list, now);
        }

        var known = Split(Get(KnownKey(list)));
        foreach (var (name, on) in now.Except(known, Names).Select(n => (n, true)).Concat(known.Except(now, Names).Select(n => (n, false))))
        {
            Set(list, name, on);
        }

        var kept = Entries(list).Values.Where(e => !now.Contains(e.Name, Names) && Split(Get(NamesKey(list))).Contains(e.Name, Names));
        store.Set((KnownKey(list), string.Join(',', now)), (EntriesKey(list), ListFile.Write(file.Concat(kept))));
    }

    /// <summary>
    /// Puts a player on a list or takes the player off.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <param name="name">The name of the player.</param>
    /// <param name="on">True when the player is on the list; otherwise, false.</param>
    public void Set(string list, string name, bool on)
    {
        var rest = Split(Get(NamesKey(list))).Where(n => !n.Equals(name, StringComparison.OrdinalIgnoreCase));
        store.Set(NamesKey(list), string.Join(',', on ? rest.Append(name) : rest));
    }

    /// <summary>
    /// Notes whether the server's file has this player now.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <param name="name">The name of the player.</param>
    /// <param name="on">True when the player is on the list; otherwise, false.</param>
    public void SetKnown(string list, string name, bool on)
    {
        var rest = Split(Get(KnownKey(list))).Where(n => !n.Equals(name, StringComparison.OrdinalIgnoreCase));
        store.Set(KnownKey(list), string.Join(',', on ? rest.Append(name) : rest));
    }

    /// <summary>
    /// Notes that the server's file was written by us with these names.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <param name="names">The player names that the file holds.</param>
    public void SetKnown(string list, IEnumerable<string> names) => store.Set(KnownKey(list), string.Join(',', names));

    /// <summary>
    /// Keeps the reason of a ban until the server has it.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <param name="name">The name of the player.</param>
    /// <param name="reason">The reason of the ban.</param>
    /// <param name="now">The time of the ban.</param>
    public void SetReason(string list, string name, string reason, DateTimeOffset now)
    {
        var entries = Entries(list);
        entries[name] = ListFile.Make(list, name, Uuid(name), reason, now);
        store.Set(EntriesKey(list), ListFile.Write(entries.Values));
    }

    /// <summary>
    /// Returns the reason saved for a banned player, or null when none is known.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <param name="name">The name of the player.</param>
    /// <returns>
    /// The ban reason, or null when none is known.
    /// </returns>
    public string? Reason(string list, string name) => Entries(list).GetValueOrDefault(name)?.Reason;

    /// <summary>
    /// Returns every known ban reason, by player name.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <returns>
    /// The ban reasons by player name.
    /// </returns>
    public Dictionary<string, string> Reasons(string list) => Entries(list).Values.Where(e => e.Reason is not null).ToDictionary(e => e.Name, e => e.Reason!, Names);

    /// <summary>
    /// Returns the players of the file. A player without a known UUID is left out, because only the running server can look it up.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <param name="now">The time recorded for new bans.</param>
    /// <returns>
    /// The entries of the file.
    /// </returns>
    public ListEntry[] File(string list, DateTimeOffset now)
    {
        var entries = Entries(list);
        var level = (Current.Length > 0 ? new WorldValues(store).Effective(Current, OpLevel) : null) ?? "4";
        return [.. Effective(list).Select(n => entries.GetValueOrDefault(n) is { Uuid: not null } e ? e
            : Uuid(n) is { } uuid ? ListFile.Make(list, n, uuid, entries.GetValueOrDefault(n)?.Reason, now, level) : null).OfType<ListEntry>()];
    }

    /// <summary>
    /// Remembers a change that was made before the list was ever read.
    /// </summary>
    /// <param name="list">The list to use, which is whitelist, ops or bans.</param>
    /// <param name="name">The name of the player.</param>
    /// <param name="change">The change, which is add, add with a reason, or remove.</param>
    public void Wait(string list, string name, string change)
    {
        Drop(WaitingKeys(list).Where(k => k.Name.Equals(name, StringComparison.OrdinalIgnoreCase)));
        store.Set($"{WaitingPrefix}{list}/{name}", change);
    }

    private static string NamesKey(string list) => "names:" + list;

    private static string KnownKey(string list) => "known:" + list;

    private static string EntriesKey(string list) => "entries:" + list;

    private static string[] Split(string? names) => names?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];

    private string? Get(string key) => store.All.GetValueOrDefault(key);

    private Dictionary<string, ListEntry> Entries(string list)
    {
        var entries = new Dictionary<string, ListEntry>(Names);
        foreach (var e in ListFile.Parse(Get(EntriesKey(list)) ?? "[]"))
        {
            entries[e.Name] = e;
        }

        return entries;
    }

    // any list or the player details had this player once
    private string? Uuid(string name) =>
        All.Select(l => Entries(l).GetValueOrDefault(name)?.Uuid).FirstOrDefault(u => u is not null)
        ?? store.All.Where(kv => kv.Key.Equals(PlayerDetailAdmin.PlayerPrefix + name, StringComparison.OrdinalIgnoreCase)).Select(kv => PlayerKnown.Parse(kv.Value).Uuid).FirstOrDefault();

    // everything that is there is the list, changes made before the first read go on top
    private void Begin(string list, string[] names)
    {
        store.Set((NamesKey(list), string.Join(',', names)), (KnownKey(list), string.Join(',', names)));
        var waiting = WaitingKeys(list);
        foreach (var (name, _, value) in waiting)
        {
            var words = value.Split(' ', 2);
            Set(list, name, words[0] == "add");
            if (words.Length > 1)
            {
                SetReason(list, name, words[1], DateTimeOffset.UtcNow);
            }
        }

        Drop(waiting);
    }

    private (string Name, string Key, string Value)[] WaitingKeys(string list)
    {
        var mine = $"{WaitingPrefix}{list}/";
        return [.. store.All.Where(kv => kv.Key.StartsWith(mine, StringComparison.Ordinal)).Select(kv => (kv.Key[mine.Length..], kv.Key, kv.Value))];
    }

    private void Drop(IEnumerable<(string Name, string Key, string Value)> waiting)
    {
        foreach (var (_, key, _) in waiting)
        {
            store.Set(key, null);
        }
    }
}
