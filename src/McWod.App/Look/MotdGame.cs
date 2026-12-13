using System.Globalization;
using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Look;
using McWod.Minecraft.Server;
using McWod.Worlds.Admin;

namespace McWod.App.Look;

/// <summary>
/// Asks the running game for tps, day, pvp and seed over rcon.
/// </summary>
internal sealed partial class MotdGame
{
    private readonly ServerAdmin _admin;

    /// <summary>
    /// Initializes a new instance of the <see cref="MotdGame"/> class. It reads through the given admin.
    /// </summary>
    /// <param name="admin">The admin client for rcon and tps.</param>
    internal MotdGame(ServerAdmin admin) => _admin = admin;

    /// <summary>
    /// Reads one world once and returns the update to apply to the memory. A command the server lacks changes nothing.
    /// </summary>
    /// <param name="world">The level-name of the world to read.</param>
    /// <param name="seed">The known seed, or null to ask the server.</param>
    /// <param name="version">The Minecraft version name.</param>
    /// <param name="ct">The token that cancels the reads.</param>
    /// <returns>
    /// A task with the change that puts the answers into the memory.
    /// </returns>
    internal async Task<Func<MotdMemory, MotdMemory>> ReadAsync(string world, string? seed, string? version, CancellationToken ct)
    {
        // 26.1 moved the days to the day timeline
        var dayQuery = GameVersions.ParseVersion(version) is { Major: >= 26 } ? "time query minecraft:day repetition" : "time query day";
        var tps = await _admin.TpsAsync(ct).ConfigureAwait(false);
        var day = await AskAsync(dayQuery, Day(), ct).ConfigureAwait(false);
        var pvp = await AskAsync("gamerule pvp", Pvp(), ct).ConfigureAwait(false);
        seed ??= await AskAsync("seed", Seed(), ct).ConfigureAwait(false);
        return m =>
        {
            var w = m.Worlds.GetValueOrDefault(world) ?? new MotdWorld();
            w = w with { Day = day is null ? w.Day : long.Parse(day, CultureInfo.InvariantCulture), Pvp = pvp is null ? w.Pvp : pvp == "true", Seed = seed ?? w.Seed };
            return m with { Tps = tps ?? m.Tps, Worlds = new Dictionary<string, MotdWorld>(m.Worlds, StringComparer.Ordinal) { [world] = w } };
        };
    }

    // "The time is 12", from 26.1 "Timeline minecraft:day has passed 12 repetition(s)"
    [GeneratedRegex(@"(?:The time is|has passed) (\d{1,18})", RegexOptions.CultureInvariant)]
    private static partial Regex Day();

    [GeneratedRegex(@"set to:? (true|false)", RegexOptions.CultureInvariant)]
    private static partial Regex Pvp();

    [GeneratedRegex(@"\[(-?\d+)\]", RegexOptions.CultureInvariant)]
    private static partial Regex Seed();

    private async Task<string?> AskAsync(string command, Regex answer, CancellationToken ct)
    {
        try
        {
            return answer.Match(await _admin.RconAsync(command, ct).ConfigureAwait(false)) is { Success: true } m ? m.Groups[1].Value : null;
        }
        catch (BackendException)
        {
            return null;
        }
    }
}
