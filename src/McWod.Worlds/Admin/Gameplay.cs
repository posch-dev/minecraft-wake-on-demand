using System.Text.RegularExpressions;

namespace McWod.Worlds.Admin;

/// <summary>
/// Holds the fixed gameplay settings, their value checks and the version switch. The names follow minecraft.wiki.
/// </summary>
public static partial class Gameplay
{
    /// <summary>
    /// Gets the key of the hardcore flag, which can only be picked when a world is made.
    /// </summary>
    public const string Hardcore = "hardcore";

    /// <summary>
    /// Gets the key of the setting that lets players be sent to this server by a transfer, available from game version 1.20.5.
    /// </summary>
    public const string AcceptsTransfers = "accepts-transfers";

    /// <summary>
    /// Gets the gameplay.json key of the old config value of transfer, which every world takes over once.
    /// </summary>
    public const string TransferLegacy = "transfer-legacy";

    /// <summary>
    /// Gets the saved-state key that records that the running server was started with the PROXY protocol.
    /// </summary>
    public const string ProxyProtocolKey = "known:proxy-protocol"; // a colon keeps MigrateLegacy off it

    /// <summary>
    /// Gets the key of the resource pack property, which may be empty.
    /// </summary>
    public const string ResourcePack = "resource-pack";

    /// <summary>
    /// Gets the key of the setting that kicks players who refuse the resource pack.
    /// </summary>
    public const string RequirePack = "require-resource-pack";

    /// <summary>
    /// Gets the key of the SHA-1 of the resource pack, which may be empty and is set from the file when the link is saved.
    /// </summary>
    public const string PackSha1 = "resource-pack-sha1";
    private const string FireRadius = "fire-spread-radius";

    private static readonly Version V115 = new(1, 15);
    private static readonly Version V117 = new(1, 17);
    private static readonly Version V1205 = new(1, 20, 5);
    private static readonly Version V1219 = new(1, 21, 9);
    private static readonly Version V12111 = new(1, 21, 11);

    // key, rule name 1.21.9-1.21.10 / camelCase before, rule name from 1.21.11
    private static readonly Dictionary<string, (string Old, string New)> Rules = new(StringComparer.Ordinal)
    {
        ["pvp"] = ("pvp", "pvp"),
        ["spawn-monsters"] = ("spawnMonsters", "spawn_monsters"),
        ["allow-nether"] = ("allowEnteringNetherUsingPortals", "allow_entering_nether_using_portals"),
        ["enable-command-block"] = ("commandBlocksEnabled", "command_blocks_work"),
        ["players-sleeping-percentage"] = ("playersSleepingPercentage", "players_sleeping_percentage"),
        ["spawn-phantoms"] = ("doInsomnia", "spawn_phantoms"),
        ["fire-tick"] = ("doFireTick", "fire_spread_radius_around_player"),
        [FireRadius] = (string.Empty, "fire_spread_radius_around_player"),
        ["keep-inventory"] = ("keepInventory", "keep_inventory"),
        ["mob-griefing"] = ("mobGriefing", "mob_griefing"),
    };

    // plain properties in every version, each world can have its own value
    private static readonly HashSet<string> Plain = new(StringComparer.Ordinal)
    {
        "allow-flight", "difficulty", "gamemode", "force-gamemode", Hardcore, "spawn-animals", "spawn-npcs", "spawn-protection",
        "max-players", "view-distance", "simulation-distance", "prevent-proxy-connections",
        "max-tick-time", "pause-when-empty-seconds", "op-permission-level", "player-idle-timeout", ResourcePack, RequirePack, PackSha1, AcceptsTransfers,
    };

    /// <summary>
    /// Gets the gamerules and the settings that were one or the other depending on the version.
    /// </summary>
    public static IReadOnlyCollection<string> Keys { get; } = [.. Rules.Keys, "allow-flight"];

    /// <summary>
    /// Gets every setting a world can have its own value of. The other properties are global.
    /// </summary>
    public static IReadOnlyCollection<string> WorldKeys { get; } = [.. Rules.Keys, .. Plain];

    /// <summary>
    /// Tells whether a value has the right shape for a setting, which is the same for every game version.
    /// </summary>
    /// <param name="key">The setting key, one of <see cref="Keys"/>.</param>
    /// <param name="value">The value to check, like false or 50.</param>
    /// <returns>
    /// True when the key is known and the value is valid; otherwise, false. Values of plain properties are checked by the wrapper.
    /// </returns>
    public static bool IsValid(string key, string value) => key switch
    {
        AcceptsTransfers or RequirePack => value is "true" or "false",
        PackSha1 => value.Length == 0 || Sha1Hex().IsMatch(value),
        _ when Plain.Contains(key) && key != "allow-flight" => true,
        "players-sleeping-percentage" => Percent().IsMatch(value),
        FireRadius => Radius().IsMatch(value),
        _ => Keys.Contains(key) && value is "true" or "false",
    };

    /// <summary>
    /// Finds out whether a setting is a property or a gamerule for the given game version, or returns null when the version does not have it.
    /// </summary>
    /// <param name="key">The setting key, one of <see cref="WorldKeys"/>.</param>
    /// <param name="v">The server version, or null when it is unknown.</param>
    /// <returns>
    /// The target, or null when the setting is not available in this version or the version is needed to tell.
    /// </returns>
    public static GameplayTarget? Resolve(string key, Version? v)
    {
        if (Plain.Contains(key))
        {
            return key == AcceptsTransfers && !(v >= V1205) ? null : new(false, key);
        }

        if (v is null)
        {
            return null;
        }

        var (old, now) = Rules[key];
        var since = key switch
        {
            "pvp" or "spawn-monsters" or "allow-nether" or "enable-command-block" => V1219,
            "players-sleeping-percentage" => V117,
            "spawn-phantoms" => V115,
            FireRadius => V12111,
            _ => new Version(0, 0),
        };

        // the four moved ones are plain properties before 1.21.9
        if (since == V1219 && v < V1219)
        {
            return new(false, key);
        }

        return v < since ? null : new(true, v >= V12111 ? now : old);
    }

    /// <summary>
    /// Returns the game's own default value of a gamerule.
    /// </summary>
    /// <param name="key">The gamerule name.</param>
    /// <returns>
    /// The default value.
    /// </returns>
    public static string RuleDefault(string key) => key switch
    {
        "players-sleeping-percentage" => "100",
        FireRadius => "128",
        "keep-inventory" => "false",
        _ => "true",
    };

    /// <summary>
    /// Returns the game's default value of a setting for a world that has no own value for it.
    /// </summary>
    /// <param name="key">The saved key, either a gamerule or a plain property.</param>
    /// <returns>
    /// The default value.
    /// </returns>
    public static string Default(string key) => key switch
    {
        _ when !Plain.Contains(key) => RuleDefault(key),
        "difficulty" => "easy",
        "gamemode" => "survival",
        "spawn-protection" => "16",
        "max-players" => "20",
        "view-distance" or "simulation-distance" => "10",
        "max-tick-time" => "60000",
        "pause-when-empty-seconds" => "60",
        "op-permission-level" => "4",
        "player-idle-timeout" => "0",
        "spawn-animals" or "spawn-npcs" => "true",
        ResourcePack or PackSha1 => string.Empty,
        _ => "false",
    };

    /// <summary>
    /// Returns the key a value is saved under. From game version 1.21.11 on, fire-tick and the fire spread radius are one rule and share a key.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="v">The server version, or null when it is unknown.</param>
    /// <returns>
    /// The key the value is saved under.
    /// </returns>
    public static string SavedKey(string key, Version? v) => key == "fire-tick" && v >= V12111 ? FireRadius : key;

    /// <summary>
    /// Turns a value into the form the server wants. From game version 1.21.11 on, fire-tick is the spread radius, where 0 means off.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The value as the caller set it.</param>
    /// <param name="v">The server version.</param>
    /// <returns>
    /// The value in the form of the property or gamerule.
    /// </returns>
    public static string ToServer(string key, string value, Version v) =>
        key == "fire-tick" && v >= V12111 ? (value == "true" ? "128" : "0") : value;

    /// <summary>
    /// Turns a value read from the server back into the form the caller set it in, which differs for fire-tick from 1.21.11 on.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="raw">The value as read from the server.</param>
    /// <param name="v">The server version.</param>
    /// <returns>
    /// The value in the form the caller set it.
    /// </returns>
    public static string FromServer(string key, string raw, Version v) =>
        key == "fire-tick" && v >= V12111 ? (raw == "0" ? "false" : "true") : raw;

    [GeneratedRegex("^[0-9a-fA-F]{40}$", RegexOptions.CultureInvariant)]
    private static partial Regex Sha1Hex();

    [GeneratedRegex(@"^(0|[1-9][0-9]?|100)$", RegexOptions.CultureInvariant)]
    private static partial Regex Percent();

    [GeneratedRegex(@"^(-1|0|[1-9][0-9]{0,4})$", RegexOptions.CultureInvariant)]
    private static partial Regex Radius();
}
