using System.Globalization;
using McWod.Minecraft.Server;
using McWod.Worlds.Admin;

namespace McWod.App.Settings;

/// <summary>
/// Builds the Gameplay group with the game rules of the edited world.
/// </summary>
public sealed partial class ServerForm
{
    private const int FireRadius = 128;
    private Dictionary<string, string> rules = [];

    private void BuildGameplay(IReadOnlyDictionary<string, string>? values)
    {
        rules = values is null ? [] : new Dictionary<string, string>(values);
        Begin("gameplay", $"Gameplay (world {Target ?? World})", RulesNote);
        if (values is null)
        {
            return;
        }

        var sleep = new NumberSetting("Sleep percentage", Num("players-sleeping-percentage", 100), 0, 100) { NeedsRestart = Restart("players-sleeping-percentage"), Note = "% of players in bed to skip the night" };
        AddNumber("gameplay:players-sleeping-percentage", sleep, Missing("players-sleeping-percentage"));
        Map("players-sleeping-percentage", () => RuleWords("players-sleeping-percentage", sleep.Value.ToString(CultureInfo.InvariantCulture)), sleep);
        Rule("Phantoms", "spawn-phantoms", true);
        BuildFire();
        Rule("Keep inventory", "keep-inventory", false);
        Rule("Mob griefing", "mob-griefing", true);
        Rule("Command blocks", "enable-command-block", true); // what a new world gets written
        Rule("Fly without elytra", "allow-flight", false, risky: v => v, riskText: "anyone with a fly hack stays in the air");
        Rule("PvP", "pvp", true);
        Rule("Monsters", "spawn-monsters", true);
    }

    // fire: on/off, plus the radius where the version has it (then the radius is the one value that is written)
    private void BuildFire()
    {
        var on = Rule("Fire spread", "fire-tick", true, write: false);
        if (!Avail("fire-spread-radius"))
        {
            Map("fire-tick", () => RuleWords("fire-tick", Text(on.Value)), on);
            return;
        }

        var raw = Num("fire-spread-radius", FireRadius);
        var radius = new NumberSetting("Fire spread radius", raw != 0 ? raw : FireRadius, -1, 99999) { Note = "-1 = also far from players" };
        AddNumber("gameplay:fire-spread-radius", radius, Why(), ("gameplay:fire-tick", "turn fire spread on"));
        Map("fire-spread-radius", () => radius.Changed ? RuleWords("fire-spread-radius", (on.Value ? radius.Value : 0).ToString(CultureInfo.InvariantCulture)) : RuleWords("fire-tick", Text(on.Value)), on, radius);
    }

    private Setting<bool> Rule(string label, string key, bool fallback, bool write = true, Func<bool, bool>? risky = null, string? riskText = null)
    {
        // where it is a gamerule the server ignores server.properties, a left-over line there says nothing
        var unread = Gameplay.Resolve(key, GameVersions.ParseVersion(versionText) ?? GameVersions.ParseVersion(Status?.Version)) is { IsRule: true } ? Gameplay.RuleDefault(key) == "true" : ServerProps.Flag(props, key, fallback);
        var s = new Setting<bool>(label, rules.TryGetValue(key, out var v) && v is "true" or "false" ? v == "true" : unread)
        {
            NeedsRestart = Restart(key),
            RiskyWhen = risky,
            RiskText = riskText,
        };
        AddCheck("gameplay:" + key, s, Missing(key));
        if (write)
        {
            Map(key, () => RuleWords(key, Text(s.Value)), s);
        }

        return s;
    }

    private string[] RuleWords(string key, string value) => Target is null ? ["gameplay-set", key, value] : ["gameplay-set", key, value, Target];

    private bool Avail(string key) => rules.GetValueOrDefault(key) != "unavailable";

    private int Num(string key, int fallback) =>
        rules.TryGetValue(key, out var v) && int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : fallback;

    private string? Missing(string key) => Why(Avail(key) ? null : Locks.NotInVersion(versionText));

    // a property (not a rule) in this version only counts after a restart; a rule is set right away
    private bool Restart(string key) =>
        key == "allow-flight"
        || (GameVersions.ParseVersion(versionText) is { } v && Gameplay.Resolve(key, v) is { IsRule: false });
}
