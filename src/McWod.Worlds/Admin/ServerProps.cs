using System.Globalization;
using McWod.Minecraft.Server;

namespace McWod.Worlds.Admin;

/// <summary>
/// Reads server.properties and env values as the props call hands them out.
/// </summary>
public static class ServerProps
{
    /// <summary>
    /// Gets the white-list value a new server gets, which is off because the wrapper and itzg both set it before the first start.
    /// </summary>
    public const bool WhitelistDefault = false;

    // properties are only edited from this version on
    private static readonly Version Oldest = new(1, 20, 5);
    private static readonly Version V1212 = new(1, 21, 2);

    /// <summary>
    /// Tells whether the server is a compose one, which keeps its settings in .env and lists them as env. keys in the props call.
    /// </summary>
    /// <param name="props">The result of the props call.</param>
    /// <returns>
    /// True when the type, version, RAM and chat reports can be changed; otherwise, false.
    /// </returns>
    public static bool IsCompose(IReadOnlyDictionary<string, string> props) => props.ContainsKey("env.VERSION");

    /// <summary>
    /// Tells whether the properties can be edited for this server.
    /// </summary>
    /// <param name="props">The result of the props call.</param>
    /// <param name="running">The version the running server reported, or null when unknown.</param>
    /// <returns>
    /// True unless the version is known and older than 1.20.5; otherwise, false.
    /// </returns>
    public static bool Supported(IReadOnlyDictionary<string, string> props, string? running) =>
        Release(props, running) is not { } v || v >= Oldest;

    /// <summary>
    /// Tells whether this version has the pause-when-empty-seconds property.
    /// </summary>
    /// <param name="props">The result of the props call.</param>
    /// <param name="running">The version the running server reported, or null when unknown.</param>
    /// <returns>
    /// True unless the version is known and older than 1.21.2; otherwise, false.
    /// </returns>
    public static bool HasPauseWhenEmpty(IReadOnlyDictionary<string, string> props, string? running) =>
        Release(props, running) is not { } v || v >= V1212;

    /// <summary>
    /// Tells whether this version has the spawn-animals and spawn-npcs properties.
    /// </summary>
    /// <param name="props">The result of the props call.</param>
    /// <param name="running">The version the running server reported, or null when unknown.</param>
    /// <returns>
    /// True only when the version is known and older than 1.21.2; otherwise, false.
    /// </returns>
    public static bool HasSpawnFlags(IReadOnlyDictionary<string, string> props, string? running) =>
        Release(props, running) is { } v && v < V1212;

    /// <summary>
    /// Returns the version text to show, taking the configured version before the running one.
    /// </summary>
    /// <param name="props">The result of the props call.</param>
    /// <param name="running">The version the running server reported, or null when unknown.</param>
    /// <returns>
    /// The version text like 1.21.4 or LATEST, or empty when unknown.
    /// </returns>
    public static string VersionText(IReadOnlyDictionary<string, string> props, string? running) =>
        props.GetValueOrDefault("env.VERSION") is { Length: > 0 } v ? v : running ?? string.Empty;

    /// <summary>
    /// Reads a property as a flag, where "true" is true and any other text is false, and a missing property gives the fallback.
    /// </summary>
    /// <param name="props">The result of the props call.</param>
    /// <param name="key">The property name.</param>
    /// <param name="fallback">The value to use when the property is missing.</param>
    /// <returns>
    /// The flag value of the property, or the fallback.
    /// </returns>
    public static bool Flag(IReadOnlyDictionary<string, string> props, string key, bool fallback) =>
        props.TryGetValue(key, out var v) ? v == "true" : fallback;

    /// <summary>
    /// Reads a property as a whole number, and a missing property or a text that is no number gives the fallback.
    /// </summary>
    /// <param name="props">The result of the props call.</param>
    /// <param name="key">The property name.</param>
    /// <param name="fallback">The value to use when the property is missing or is no number.</param>
    /// <returns>
    /// The number value of the property, or the fallback.
    /// </returns>
    public static int Number(IReadOnlyDictionary<string, string> props, string key, int fallback) =>
        props.TryGetValue(key, out var v) && int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : fallback;

    /// <summary>
    /// Returns the configured memory in whole gigabytes.
    /// </summary>
    /// <param name="props">The result of the props call.</param>
    /// <returns>
    /// The memory in whole gigabytes, like 8 for 8G, or 4 (the compose default) when unset or not in G.
    /// </returns>
    public static int Gigabytes(IReadOnlyDictionary<string, string> props) =>
        props.GetValueOrDefault("env.MEMORY") is { } m && m.EndsWith('G') && int.TryParse(m[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var g) ? g : 4;

    /// <summary>
    /// Returns the most memory the server may get, which is 90 percent of what the PC has beside its own use, in whole gigabytes.
    /// </summary>
    /// <param name="totalGb">The memory of the PC in GB.</param>
    /// <param name="systemGb">The memory the PC needs without Minecraft in GB.</param>
    /// <returns>
    /// The most memory in whole GB, at least 1.
    /// </returns>
    public static int MaxGigabytes(double totalGb, double systemGb) => Math.Max(1, (int)Math.Floor(0.9 * Math.Max(0, totalGb - systemGb)));

    /// <summary>
    /// Returns the memory limit together with a text that explains it, from the memory the wrapper reported.
    /// </summary>
    /// <param name="props">The result of the props call.</param>
    /// <param name="saved">The configured GB, which stays even above the limit.</param>
    /// <returns>
    /// The highest GB and a note with the numbers, or 99 and no note while the PC memory is unknown.
    /// </returns>
    public static (int Max, string? Note) RamLimit(IReadOnlyDictionary<string, string> props, int saved)
    {
        if (!long.TryParse(props.GetValueOrDefault("sys.mem-total-kb"), NumberStyles.None, CultureInfo.InvariantCulture, out var total)
            || !long.TryParse(props.GetValueOrDefault("sys.mem-system-kb"), NumberStyles.None, CultureInfo.InvariantCulture, out var system))
        {
            return (99, null);
        }

        const double Gb = 1024 * 1024;
        var max = MaxGigabytes(total / Gb, system / Gb);
        var note = $"90% of what is left after the PC's own use: {total / Gb:0.#} GB total, {system / Gb:0.#} GB used without Minecraft, so up to {max} GB.";
        return saved > max ? (saved, note + $" The saved {saved} GB is above that and stays until you change it.") : (max, note);
    }

    /// <summary>
    /// Tells whether the new version is older than the old one.
    /// </summary>
    /// <param name="from">The saved version.</param>
    /// <param name="to">The new version.</param>
    /// <returns>
    /// True when the new version is a release and lower, or the old one was LATEST (cannot tell, so ask); otherwise, false.
    /// </returns>
    public static bool IsDowngrade(string from, string to) =>
        GameVersions.ParseVersion(to) is { } b && (from.Equals("LATEST", StringComparison.OrdinalIgnoreCase) || (GameVersions.ParseVersion(from) is { } a && b < a));

    private static Version? Release(IReadOnlyDictionary<string, string> props, string? running) =>
        GameVersions.ParseVersion(props.GetValueOrDefault("env.VERSION")) ?? GameVersions.ParseVersion(running);
}
