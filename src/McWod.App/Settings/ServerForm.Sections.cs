using System.Globalization;
using McWod.Minecraft.Server;
using McWod.Worlds.Admin;

namespace McWod.App.Settings;

/// <summary>
/// Builds the property groups of the Server form.
/// </summary>
public sealed partial class ServerForm
{
    // both changed = one background run, else only the one
    private static string[] TypeAndVersion(ChoiceSetting<string> kind, string version, bool versionChanged) =>
        !kind.Changed ? ["set-version", version]
        : versionChanged ? ["set-type-version", kind.Value, version]
        : ["set-type", kind.Value];

    private void BuildContainer()
    {
        Begin("server", "Server");
        var type = props.GetValueOrDefault("env.TYPE") is { Length: > 0 } t ? t : "PAPER";

        // from 26.1 Paper keeps world_gen_settings.dat in the overworld's folder, the others only look in the world's own data folder; no number = LATEST
        var stuck = type == "PAPER" && (GameVersions.ParseVersion(versionText) is not { } from || from >= new Version(26, 1));
        ChoiceSetting<string> kind = null!;
        kind = AddChoice("type", new ChoiceSetting<string>("Type", type, Types.Contains(type) ? Types : [.. Types, type], Capitalize) { NeedsRestart = true, LockWhen = Busy, RiskyWhen = v => v != kind.Original, RiskText = stuck ? "the server will probably not start: from 26.1 on Paper stores world data where other types do not find it. Going back to Paper works" : "may break the world", BackupAdvised = true }, NeedsCompose);

        Setting<string> version = null!;
        var shown = new Setting<string>("Version", versionText)
        {
            NeedsRestart = true,
            LockWhen = Busy,
            RiskyWhen = v => v.Trim() != version.Original,
            RiskText = "may break chunks",
            TypedWhen = v => ServerProps.IsDowngrade(version.Original, v.Trim()),
            BackupAdvised = true,
        };
        version = AddText("version", shown, NeedsCompose);
        if (Elsewhere)
        {
            // another world only remembers them for its next start, one command each
            Map("type", () => ["world-build", Target!, WorldValues.Type, kind.Value], kind);
            Map("version", () => ["world-build", Target!, WorldValues.Version, version.Value.Trim()], version);
        }
        else
        {
            Map("type", () => TypeAndVersion(kind, version.Value.Trim(), version.Changed), kind, version);
        }

        var saved = ServerProps.Gigabytes(props);
        var (ramMax, ramNote) = ServerProps.RamLimit(props, saved);
        var ram = new NumberSetting("RAM (GB)", saved, 1, ramMax) { NeedsRestart = true, Note = ramNote };
        AddNumber("ram", ram, NeedsCompose);
        Map("ram", () => ["set-ram", $"{ram.Value}G"], ram);
    }

    private void BuildSecurity()
    {
        Begin("security", "Security & access");
        var reports = new Setting<bool>("Chat reports", props.GetValueOrDefault("env.ENFORCE_SECURE_PROFILE") == "TRUE") { NeedsRestart = true, Note = "off = a chat mod keeps them away" };
        AddCheck("chat-reports", reports, NeedsCompose);
        Map("chat-reports", () => ["set-chat-reports", reports.Value ? "on" : "off"], reports);
        var paper = props.GetValueOrDefault("env.TYPE") is { Length: > 0 } pt ? pt == "PAPER" : props.ContainsKey("allow-end");
        var end = new Setting<bool>("The End", ServerProps.Flag(props, "allow-end", true)) { NeedsRestart = true, Note = "off = no way to the End (allow-end)" };
        AddCheck("allow-end", end, Why(paper ? null : Locks.OnlyPaper));
        Map("allow-end", () => ["end-set", end.Value ? "on" : "off"], end);
        var cracked = new Setting<bool>("Cracked", !ServerProps.Flag(props, "online-mode", true)) { NeedsRestart = true, RiskyWhen = v => v, RiskText = "anyone can join as anyone" };
        AddCheck("online-mode", cracked, Why());
        Map("online-mode", () => Words("online-mode", Text(!cracked.Value)), cracked);
        var list = Check("Whitelist", "white-list", ServerProps.WhitelistDefault, risky: v => !v, riskText: "anyone who finds the server can join");
        Check("Enforce whitelist", "enforce-whitelist", false, needs: (list, "turn the whitelist on"));
        Check("Block proxy connections", "prevent-proxy-connections", false, risky: v => v, riskText: "players come through McWOD, this can block every join");
    }

    private void BuildPerformance()
    {
        Begin("performance", "Performance");
        Number("View distance", "view-distance", 10, 3, 32);
        Number("Simulation distance", "simulation-distance", 10, 3, 32);
        Switched("Tick watchdog", "Watchdog limit (ms)", "max-tick-time", -1, 60000, 1, 3600000);
        Switched("Pause when empty", "Pause after (s)", "pause-when-empty-seconds", -1, 60, 0, 86400, ServerProps.HasPauseWhenEmpty(props, Status?.Version) ? null : Locks.FromPause);
    }

    private void BuildAdmin()
    {
        Begin("admin", "Admin");
        Number("Slots", "max-players", 20, 1, 1000);
        Pick("Difficulty", "difficulty", "easy", ["peaceful", "easy", "normal", "hard"]);
        Pick("Game mode", "gamemode", "survival", ["survival", "creative", "adventure", "spectator"]);
        Check("Force game mode", "force-gamemode", false, note: "everyone joins in the default mode");
        Number("Spawn protection", "spawn-protection", 16, 0, 999, "blocks around spawn, 0 = off");
        var spawnFlags = ServerProps.HasSpawnFlags(props, Status?.Version);
        Check("Spawn animals", "spawn-animals", true, missing: spawnFlags ? null : Locks.SpawnRemoved);
        Check("Spawn villagers", "spawn-npcs", true, missing: spawnFlags ? null : Locks.SpawnRemoved);
        var noTransfer = GameVersions.ParseVersion(versionText) is { } pv && Gameplay.Resolve(Gameplay.AcceptsTransfers, pv) is null;
        Check("Transfer to the server", Gameplay.AcceptsTransfers, false, missing: noTransfer ? Locks.NotInVersion(versionText) : null, note: "players join McWOD, then connect straight to the server; the host is set on the McWOD page");
        Number("OP permission level", "op-permission-level", 4, 0, 4);
        Switched("Kick when idle", "Idle minutes", "player-idle-timeout", 0, 30, 1, 100000);
    }

    private void BuildTechnical()
    {
        Begin("technical", "Technical");
        Check("Server query", "enable-query", false);
        var pack = new Setting<string>("Resource pack URL", props.GetValueOrDefault("resource-pack", string.Empty)) { NeedsRestart = true, Note = "http(s) link, empty = no pack" };
        AddText("resource-pack", pack, Why());
        Map(Gameplay.ResourcePack, () => Words(Gameplay.ResourcePack, pack.Value.Trim()), pack);
        Check("Require resource pack", Gameplay.RequirePack, false, note: "players who decline the pack are kicked");
        var sum = new Setting<string>("Resource pack SHA-1", props.GetValueOrDefault(Gameplay.PackSha1, string.Empty)) { NeedsRestart = true, Note = "filled in when the link is saved, overwrite if the pack changes under the same link" };
        AddText(Gameplay.PackSha1, sum, Why());
        Map(Gameplay.PackSha1, () => Words(Gameplay.PackSha1, sum.Value.Trim()), sum);
    }

    private Setting<bool> Check(string label, string key, bool fallback, (Setting<bool> On, string Reason)? needs = null, string? missing = null, Func<bool, bool>? risky = null, string? riskText = null, string? note = null)
    {
        var s = new Setting<bool>(label, ServerProps.Flag(props, key, fallback)) { NeedsRestart = true, RiskyWhen = risky, RiskText = riskText, Note = note };
        AddCheck(key, s, Why(missing), Need(needs));
        Map(key, () => Words(key, Text(s.Value)), s);
        return s;
    }

    private void Number(string label, string key, int fallback, int min, int max, string? note = null)
    {
        var s = new NumberSetting(label, ServerProps.Number(props, key, fallback), min, max) { NeedsRestart = true, Note = note };
        AddNumber(key, s, Why());
        Map(key, () => Words(key, s.Value.ToString(CultureInfo.InvariantCulture)), s);
    }

    private void Pick(string label, string key, string fallback, string[] options)
    {
        var s = new ChoiceSetting<string>(label, props.GetValueOrDefault(key, fallback), options) { NeedsRestart = true };
        AddChoice(key, s, Why());
        Map(key, () => Words(key, s.Value), s);
    }

    // one property that is a switch plus a number: the switch off writes the off value
    private void Switched(string flagLabel, string numberLabel, string key, int off, int fallbackOn, int min, int max, string? missing = null)
    {
        var raw = ServerProps.Number(props, key, fallbackOn);
        var on = new Setting<bool>(flagLabel, raw != off) { NeedsRestart = true };
        AddCheck(key + ":on", on, Why(missing));
        var amount = new NumberSetting(numberLabel, raw != off ? raw : fallbackOn, min, max) { NeedsRestart = true };
        AddNumber(key, amount, Why(missing), (key + ":on", $"turn {flagLabel.ToLowerInvariant()} on"));
        Map(key, () => Words(key, (on.Value ? amount.Value : off).ToString(CultureInfo.InvariantCulture)), on, amount);
    }

    private (string Id, string Reason)? Need((Setting<bool> On, string Reason)? needs) => needs is { } n ? (Rows.First(r => r.Setting == n.On).Field.Id, n.Reason) : null;
}
