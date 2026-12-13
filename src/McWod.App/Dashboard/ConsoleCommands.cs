using McWod.Minecraft.Server;

namespace McWod.App.Dashboard;

/// <summary>
/// Provides the command names the console completes with Tab, per server version.
/// </summary>
public static class ConsoleCommands
{
    // name, first version that has it; shortcut: hand-kept list of the common ones, add when a release adds a command
    private static readonly (string Name, string Since)[] All =
    [
        ("advancement", "1.12"), ("attribute", "1.16"), ("ban", "1.7"), ("ban-ip", "1.7"), ("banlist", "1.7"), ("bossbar", "1.13"),
        ("clear", "1.7"), ("clone", "1.7"), ("damage", "1.19.4"), ("data", "1.13"), ("datapack", "1.13"), ("debug", "1.7"),
        ("defaultgamemode", "1.7"), ("deop", "1.7"), ("difficulty", "1.7"), ("effect", "1.7"), ("enchant", "1.7"), ("execute", "1.7"),
        ("experience", "1.7"), ("fill", "1.7"), ("fillbiome", "1.19.3"), ("forceload", "1.13"), ("function", "1.12"), ("gamemode", "1.7"),
        ("gamerule", "1.7"), ("give", "1.7"), ("help", "1.7"), ("item", "1.17"), ("kick", "1.7"), ("kill", "1.7"), ("list", "1.7"),
        ("locate", "1.7"), ("loot", "1.14"), ("me", "1.7"), ("msg", "1.7"), ("op", "1.7"), ("pardon", "1.7"), ("pardon-ip", "1.7"),
        ("particle", "1.7"), ("place", "1.19"), ("playsound", "1.7"), ("publish", "1.7"), ("random", "1.20.3"), ("recipe", "1.12"),
        ("reload", "1.7"), ("return", "1.20.3"), ("ride", "1.19.4"), ("save-all", "1.7"), ("save-off", "1.7"), ("save-on", "1.7"),
        ("say", "1.7"), ("schedule", "1.14"), ("scoreboard", "1.7"), ("seed", "1.7"), ("setblock", "1.7"), ("setidletimeout", "1.7"),
        ("setworldspawn", "1.7"), ("spawnpoint", "1.7"), ("spectate", "1.9"), ("spreadplayers", "1.7"), ("stop", "1.7"), ("stopsound", "1.9"),
        ("summon", "1.7"), ("tag", "1.9"), ("team", "1.9"), ("teammsg", "1.13"), ("teleport", "1.13"), ("tell", "1.7"), ("tellraw", "1.7"),
        ("tick", "1.20.3"), ("time", "1.7"), ("title", "1.8"), ("tp", "1.7"), ("transfer", "1.20.5"), ("trigger", "1.13"), ("weather", "1.7"),
        ("whitelist", "1.7"), ("worldborder", "1.7"), ("xp", "1.7"),
    ];

    /// <summary>
    /// Returns the commands the given server version has.
    /// </summary>
    /// <param name="version">The version name from status; null or an unknown version yields all commands.</param>
    /// <returns>
    /// The command names without the slash, sorted.
    /// </returns>
    public static string[] For(string? version)
    {
        var v = GameVersions.ParseVersion(version);
        return [.. All.Where(c => v is null || Version.Parse(c.Since) <= v).Select(c => c.Name).Order(StringComparer.Ordinal)];
    }
}
