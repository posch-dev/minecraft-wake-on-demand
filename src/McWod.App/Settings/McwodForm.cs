using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Host.Net;

namespace McWod.App.Settings;

/// <summary>
/// Settings form for McWOD itself; its values are saved to config.yml.
/// </summary>
public sealed class McwodForm : SettingsForm
{
    private const string DiskNote = "0 = off, warns only below both";
    private readonly List<(ISettingValue Setting, Action<McWodConfig> Write)> writes = [];
    private readonly Dictionary<string, Setting<string>> lists = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="McwodForm"/> class. It builds the form rows from the saved config.
    /// </summary>
    /// <param name="cfg">The config as it is in the file.</param>
    public McwodForm(McWodConfig cfg)
    {
        var s = cfg.Servers[0];
        Begin("server-pc", "Server PC");
        Str("ip", new Setting<string>("Server PC IP", s.Ip) { NeedsRestart = true }, (c, v) => c.Servers[0].Ip = v);
        Str("mac", new Setting<string>("MAC", s.Mac) { NeedsRestart = true }, (c, v) => c.Servers[0].Mac = v);
        Str("ssh-user", new Setting<string>("SSH user", s.Ssh.User) { NeedsRestart = true }, (c, v) => c.Servers[0].Ssh.User = v);
        Num("ssh-port", new NumberSetting("SSH port", s.Ssh.Port, 1, 65535) { NeedsRestart = true }, (c, v) => c.Servers[0].Ssh.Port = v);
        Str("ssh-key", new Setting<string>("SSH key path", s.Ssh.KeyPath) { NeedsRestart = true, Note = "empty = default" }, (c, v) => c.Servers[0].Ssh.KeyPath = v);
        Str("container", new Setting<string>("Container name", s.ContainerName) { NeedsRestart = true }, (c, v) => c.Servers[0].ContainerName = v);
        Num("mc-port", new NumberSetting("Minecraft port", s.McPort, 1, 65535) { NeedsRestart = true }, (c, v) => c.Servers[0].McPort = v);
        Num("disk-percent", new NumberSetting("Disk warning below (%)", s.Disk.MinPercent, 0, 100) { Note = DiskNote }, (c, v) => c.Servers[0].Disk.MinPercent = v);
        Num("disk-gb", new NumberSetting("Disk warning below (GB)", s.Disk.MinGb, 0, 100000) { Note = DiskNote }, (c, v) => c.Servers[0].Disk.MinGb = v);

        Begin("wake", "Wake");
        Pick("wol", new ChoiceSetting<string>("Wake method", s.Wol.Mode, ["broadcast", "unicast"]) { NeedsRestart = true }, (c, v) => c.Servers[0].Wol.Mode = v);
        Str("broadcast", new Setting<string>("Broadcast address", s.Wol.BroadcastAddress) { NeedsRestart = true }, (c, v) => c.Servers[0].Wol.BroadcastAddress = v, ("wol=broadcast", "only for broadcast"));
        Num("boot", new NumberSetting("Boot timeout (s)", s.Timeouts.Boot, 1, 3600), (c, v) => c.Servers[0].Timeouts.Boot = v);

        Begin("sleep", "Sleep");
        const string SleepOff = "turn auto sleep on";
        Toggle("sleep", new Setting<bool>("Auto sleep", s.Sleep.Enabled), (c, v) => c.Servers[0].Sleep.Enabled = v);
        Num("idle", new NumberSetting("Sleep after (min)", s.Sleep.IdleMinutes, 1, 1440), (c, v) => c.Servers[0].Sleep.IdleMinutes = v, ("sleep", SleepOff));
        Num("watts", new NumberSetting("Server power draw (W)", s.PowerWatts, 0, 10000) { Note = "0 = unknown, then no kWh saved" }, (c, v) => c.Servers[0].PowerWatts = v);
        Pick("sleep-mode", new ChoiceSetting<string>("Sleep mode", s.Sleep.Mode, ["stop", "suspend"]) { Note = "suspend needs sudo on the server" }, (c, v) => c.Servers[0].Sleep.Mode = v, ("sleep", SleepOff));
        Toggle("sleep-backup", new Setting<bool>("Wait for backup first", s.Sleep.WaitForBackup), (c, v) => c.Servers[0].Sleep.WaitForBackup = v, ("sleep", SleepOff));

        Begin("schedule", "Schedule");
        Str("forced-off", new Setting<string>("Forced off", ScheduleText.Format(s.Schedules, "off")) { Note = "e.g. mon,fri 23:00-07:00, empty = none" }, (c, v) => ScheduleText.Set(c.Servers[0].Schedules, "off", v));
        Str("forced-on", new Setting<string>("Forced on", ScheduleText.Format(s.Schedules, "on")) { Note = "e.g. sat 18:00-23:00, empty = none" }, (c, v) => ScheduleText.Set(c.Servers[0].Schedules, "on", v));

        Begin("proxy", "Proxy");
        Num("listen", new NumberSetting("Listen port", cfg.Watcher.ListenPort, 1, 65535) { NeedsRestart = true }, (c, v) => c.Watcher.ListenPort = v);
        List("hostnames", new Setting<string>("Allowed hostnames", string.Join(", ", cfg.Watcher.AllowedHostnames)) { Note = "comma list, empty = any; DuckDNS: its name" }, c => c.Watcher.AllowedHostnames);
        Toggle("rate", new Setting<bool>("Rate limit", cfg.Watcher.RateLimit.Enabled) { NeedsRestart = true }, (c, v) => c.Watcher.RateLimit.Enabled = v);
        Num("rate-max", new NumberSetting("Connections per IP/min", cfg.Watcher.RateLimit.MaxPerMinute, 1, 10000), (c, v) => c.Watcher.RateLimit.MaxPerMinute = v, ("rate", "turn rate limit on"));

        Begin("domain", "Domain");
        const string DuckOff = "turn DuckDNS on";
        Toggle("duckdns", new Setting<bool>("DuckDNS", cfg.DuckDns.Enabled) { NeedsRestart = true }, (c, v) => c.DuckDns.Enabled = v);
        Str("duck-domain", new Setting<string>("Subdomain", cfg.DuckDns.Domain) { NeedsRestart = true }, (c, v) => c.DuckDns.Domain = v, ("duckdns", DuckOff));
        Str("duck-token", new Setting<string>("Token", cfg.DuckDns.Token, v => v.Length == 0 ? v : "hidden") { NeedsRestart = true }, (c, v) => c.DuckDns.Token = v, ("duckdns", DuckOff), secret: true);
        Num("duck-hours", new NumberSetting("Update every (h)", cfg.DuckDns.UpdateIntervalHours, 1, 168) { NeedsRestart = true }, (c, v) => c.DuckDns.UpdateIntervalHours = v, ("duckdns", DuckOff));
        Str("transfer-host", new Setting<string>("Public host", cfg.Transfer.Host) { Note = "only for Transfer: the full name players from outside get sent to, e.g. example.duckdns.org" }, (c, v) => c.Transfer.Host = v);
        Num("transfer-port", new NumberSetting("Public port", cfg.Transfer.Port, 1, 65535) { Note = "only for Transfer: the port your router forwards to the server PC" }, (c, v) => c.Transfer.Port = v);

        Begin("transfer", "Transfer");
        List("transfer-nets", new Setting<string>("Local networks", string.Join(", ", cfg.Transfer.LocalNetworks)) { NeedsRestart = true, Note = "CIDR, empty = private IPs" }, c => c.Transfer.LocalNetworks);

        Begin("log", "Log");
        Str("log-file", new Setting<string>("Log file", cfg.Log.File) { NeedsRestart = true, Note = "empty = stdout" }, (c, v) => c.Log.File = v);
        Num("log-mb", new NumberSetting("Max size per file (MB)", cfg.Log.MaxSizeMb, 1, 1024) { NeedsRestart = true }, (c, v) => c.Log.MaxSizeMb = v);
        Num("log-keep", new NumberSetting("Rotated files kept", cfg.Log.Keep, 0, 50) { NeedsRestart = true }, (c, v) => c.Log.Keep = v);
        Pick("log-level", new ChoiceSetting<string>("Record from level", cfg.Log.Level, [.. LogEvents.Levels]) { Note = "debug adds SSH commands and webhook sends" }, (c, v) => c.Log.Level = v);

        Begin("web", "Web");
        const string NoPasswordRisk = "anyone on the network can control the server, restore backups, delete worlds and read the DuckDNS token and webhook links";
        Setting<bool> password = null!;
        ChoiceSetting<string> reach = null!;

        // password already off: the choice that opens the LAN has to warn, once
        bool OpensLan() => reach.Value == WebConfig.Lan && !password.Value && !password.Changed;
        reach = new ChoiceSetting<string>("Web reachable from", cfg.Web.ReachableFrom, [WebConfig.Localhost, WebConfig.Lan]) { NeedsRestart = true, Note = "localhost = this device only, from outside via ssh -L", RiskyWhen = _ => reach.Changed && OpensLan(), RiskText = "no password needed, " + NoPasswordRisk };
        password = new Setting<bool>("Require password", cfg.Web.RequirePassword) { Note = "saved password stays when off", RiskyWhen = v => !v && reach.Value == WebConfig.Lan, RiskText = NoPasswordRisk };
        Num("web-port", new NumberSetting("Web port", cfg.Web.Port, 1, 65535) { NeedsRestart = true, Note = "default 28565" }, (c, v) => c.Web.Port = v);
        Pick("web-reach", reach, (c, v) => c.Web.ReachableFrom = v);
        Toggle("web-password", password, (c, v) => c.Web.RequirePassword = v, ("web-reach=lan", "only for LAN access"));

        Begin("updates", "Updates");
        Toggle("update-auto", new Setting<bool>("Auto Update", cfg.Update.Auto) { Note = "installs a release 2 days after it is out, when nobody plays. A new major version only gets reported" }, (c, v) => c.Update.Auto = v);
        Str("repo", new Setting<string>("Release repo", cfg.Update.Repo) { NeedsRestart = true, Note = "owner/name" }, (c, v) => c.Update.Repo = v);
    }

    /// <inheritdoc/>
    public override string Area => "mcwod";

    /// <summary>
    /// Splits names or networks that were typed separated by commas or spaces.
    /// </summary>
    /// <param name="text">The typed text.</param>
    /// <returns>
    /// The separate names or networks.
    /// </returns>
    public static List<string> Split(string text) => [.. text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>
    /// Applies only the added and removed names to a list, so names saved elsewhere in the meantime stay.
    /// </summary>
    /// <param name="list">The list fresh from the file, edited in place.</param>
    /// <param name="edit">The list as text, saved and edited.</param>
    public static void Merge(List<string> list, Setting<string> edit)
    {
        var (before, after) = (Split(edit.Original), Split(edit.Value));
        var removed = before.Except(after).ToList();
        list.RemoveAll(n => removed.Contains(n, StringComparer.OrdinalIgnoreCase));
        list.AddRange(after.Except(before).Where(n => !list.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList());
    }

    /// <summary>
    /// Puts edits in like the other Apply, but a name list only receives what was added and removed since the page loaded it.
    /// </summary>
    /// <param name="values">The field ids mapped to their values as text.</param>
    /// <param name="loaded">The values the edits started from; a list without one is replaced.</param>
    public void Apply(IReadOnlyDictionary<string, string> values, IReadOnlyDictionary<string, string> loaded)
    {
        var merged = new Dictionary<string, string>(values);
        foreach (var (id, list) in lists.Where(l => values.ContainsKey(l.Key) && loaded.ContainsKey(l.Key)))
        {
            var names = Split(list.Original);
            Merge(names, new Setting<string>(list.Label, loaded[id]) { Value = values[id] });
            merged[id] = string.Join(", ", names);
        }

        Apply(merged);
    }

    /// <summary>
    /// Writes the changed settings into a config that was read fresh from the file.
    /// </summary>
    /// <param name="config">The config to edit.</param>
    public void Write(McWodConfig config)
    {
        writes.Where(w => w.Setting.Changed).ToList().ForEach(w => w.Write(config));

        // an overlap typed by hand stays savable until a window itself is edited
        if (Rows.Any(r => r.Field.Id is "forced-on" or "forced-off" && r.Setting.Changed))
        {
            ScheduleText.CheckOverlap(config.Servers[0].Schedules);
        }
    }

    private void Str(string id, Setting<string> s, Action<McWodConfig, string> write, (string Id, string Reason)? needs = null, bool secret = false)
    {
        AddText(id, s, needs: needs, secret: secret);
        writes.Add((s, c => write(c, s.Value.Trim())));
    }

    private void List(string id, Setting<string> s, Func<McWodConfig, List<string>> list, (string Id, string Reason)? needs = null)
    {
        lists[id] = AddText(id, s, needs: needs);
        writes.Add((s, c => Merge(list(c), s)));
    }

    private void Num(string id, NumberSetting s, Action<McWodConfig, int> write, (string Id, string Reason)? needs = null)
    {
        AddNumber(id, s, needs: needs);
        writes.Add((s, c => write(c, s.Value)));
    }

    private void Toggle(string id, Setting<bool> s, Action<McWodConfig, bool> write, (string Id, string Reason)? needs = null)
    {
        AddCheck(id, s, needs: needs);
        writes.Add((s, c => write(c, s.Value)));
    }

    private void Pick(string id, ChoiceSetting<string> s, Action<McWodConfig, string> write, (string Id, string Reason)? needs = null)
    {
        AddChoice(id, s, needs: needs);
        writes.Add((s, c => write(c, s.Value)));
    }
}
