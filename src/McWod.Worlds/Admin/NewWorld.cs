using System.Text.RegularExpressions;
using McWod.Core;

namespace McWod.Worlds.Admin;

/// <summary>
/// Holds what a new world needs: the checks and the control calls that create it.
/// </summary>
public static partial class NewWorld
{
    /// <summary>
    /// Gets the last world-create word of a hardcore world.
    /// </summary>
    internal const string HardcoreWord = Gameplay.Hardcore + "=true";

    /// <summary>
    /// Gets the word that carries the symbol of a new world, which the wrapper never sees.
    /// </summary>
    internal const string ItemWord = "item=";

    /// <summary>
    /// Gets the prefix of the version and type words, which are the wrapper's own names.
    /// </summary>
    internal const string BuildWord = "mc-";

    /// <summary>
    /// Gets the level-type values a new world can have. The first one is the default.
    /// </summary>
    public static IReadOnlyList<string> LevelTypes { get; } = ["normal", "flat", "large_biomes", "amplified", "single_biome_surface"];

    /// <summary>
    /// Gets the server types a world can have.
    /// </summary>
    public static IReadOnlyList<string> ServerTypes { get; } = ["VANILLA", "PAPER", "FABRIC", "FORGE"];

    /// <summary>
    /// Checks the new-world form the way the wrapper will, and returns an error text or null when it is fine.
    /// </summary>
    /// <param name="name">The world directory name.</param>
    /// <param name="seed">The seed, or empty for a random one.</param>
    /// <param name="existing">The world names that are taken already.</param>
    /// <returns>
    /// The error text that says what is wrong, or null when the form is fine.
    /// </returns>
    public static string? Check(string name, string seed, IEnumerable<string> existing)
    {
        if (!WorldName.IsValid(name))
        {
            return "Name: 1-32 letters, digits, - or _, starting with a letter or digit.";
        }

        if (existing.Contains(name, StringComparer.Ordinal))
        {
            return $"A world called {WorldName.Shown(name)} exists already.";
        }

        return seed.Length > 0 && !Seed().IsMatch(seed) ? "Seed: up to 32 letters, digits or _, a minus in front is fine." : null;
    }

    /// <summary>
    /// Builds the control calls in order: the two new-world properties first, then the world itself.
    /// </summary>
    /// <param name="name">The checked world name.</param>
    /// <param name="seed">The checked seed, which may be empty.</param>
    /// <param name="levelType">One of <see cref="LevelTypes"/>.</param>
    /// <param name="structures">True to generate structures.</param>
    /// <param name="hardcore">True for one life that cannot be changed later.</param>
    /// <param name="item">The symbol of the world, or null for a random free one.</param>
    /// <param name="settings">More world settings (<see cref="Gameplay.WorldKeys"/>), or null for the game's defaults.</param>
    /// <param name="version">The Minecraft version of the world, or null for the server's.</param>
    /// <param name="type">The server type of the world, or null for the server's.</param>
    /// <returns>
    /// The control calls in order, each with its command and arguments.
    /// </returns>
    public static IReadOnlyList<(string Cmd, string[] Args)> Calls(string name, string seed, string levelType, bool structures, bool hardcore, string? item = null, IReadOnlyDictionary<string, string>? settings = null, string? version = null, string? type = null) =>
    [
        ("props-set", ["level-type", levelType]),
        ("props-set", ["generate-structures", structures ? "true" : "false"]),
        ("world-create", [.. new[] { name, seed, hardcore ? HardcoreWord : string.Empty, item is null ? string.Empty : ItemWord + item }.Concat((settings ?? new Dictionary<string, string>()).Select(s => $"{s.Key}={s.Value}")).Concat(version is null ? [] : [BuildWord + "version=" + version]).Concat(type is null ? [] : [BuildWord + "type=" + type]).Where(a => a.Length > 0)]),
    ];

    /// <summary>
    /// Returns the settings of a new world for a version. Settings the version does not have are "unavailable", in the form the gameplay call gives, and the rest are the game's defaults.
    /// </summary>
    /// <param name="v">The version, or null when unknown, in which case nothing is marked.</param>
    /// <returns>
    /// The settings of the new world, with unavailable ones set to "unavailable".
    /// </returns>
    public static Dictionary<string, string> Defaults(Version? v) =>
        v is null ? [] : Gameplay.Keys.Where(k => Gameplay.Resolve(k, v) is null).ToDictionary(k => k, _ => "unavailable");

    /// <summary>
    /// Tells whether a text is a version word the server takes.
    /// </summary>
    /// <param name="version">The version text, like 1.21.4.</param>
    /// <returns>
    /// True when the server takes the version word; otherwise, false.
    /// </returns>
    public static bool VersionOk(string version) => WorldSwitch.VersionWord().IsMatch(version);

    /// <summary>
    /// Checks the settings of a new world and returns an error text, or null when they are fine.
    /// </summary>
    /// <param name="settings">The setting names with their values.</param>
    /// <param name="target">The version the world gets, or null when unknown.</param>
    /// <param name="name">The name of that version, for the error text.</param>
    /// <returns>
    /// The "setting: what is wrong" text of the first bad setting, or null when all are fine.
    /// </returns>
    public static string? CheckSettings(IReadOnlyDictionary<string, string> settings, Version? target, string name) =>
        settings.Select(s =>
            !Gameplay.WorldKeys.Contains(s.Key) ? $"{s.Key}: unknown setting"
            : Gameplay.Resolve(Gameplay.SavedKey(s.Key, target), target) is null ? $"{s.Key}: not available in {name}"
            : !ValueOk(s.Key, s.Value) ? $"{s.Key}: bad value"
            : null).FirstOrDefault(p => p is not null);

    /// <summary>
    /// Takes the item word off the world-create arguments and returns the rest with the item.
    /// </summary>
    /// <param name="args">The world-create arguments.</param>
    /// <returns>
    /// The arguments without the item word, and the item, or null when there was none.
    /// </returns>
    public static (string[] Args, string? Item) SplitItem(string[] args) =>
        args.LastOrDefault(a => a.StartsWith(ItemWord, StringComparison.Ordinal)) is { } word ? ([.. args.Where(a => a != word)], word[ItemWord.Length..]) : (args, null);

    /// <summary>
    /// Checks one value of a world setting for its kind. The version check is separate.
    /// </summary>
    /// <param name="key">One of <see cref="Gameplay.WorldKeys"/>.</param>
    /// <param name="value">The value text.</param>
    /// <returns>
    /// True when the value is good for the setting; otherwise, false.
    /// </returns>
    internal static bool ValueOk(string key, string value) => Gameplay.Keys.Contains(key) || key == Gameplay.AcceptsTransfers
        ? Gameplay.IsValid(key, value)
        : Gameplay.Default(key) switch
        {
            "true" or "false" => value is "true" or "false",
            [>= '0' and <= '9', ..] => Number().IsMatch(value),
            _ => key switch { "difficulty" => value is "peaceful" or "easy" or "normal" or "hard", "gamemode" => value is "survival" or "creative" or "adventure" or "spectator", _ => true },
        };

    [GeneratedRegex("^-?[0-9]{1,9}$")]
    private static partial Regex Number();

    [GeneratedRegex("^-?[A-Za-z0-9_]{1,32}$")]
    private static partial Regex Seed();
}
