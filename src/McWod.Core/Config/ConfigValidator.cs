using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Core.Events;

namespace McWod.Core.Config;

/// <summary>
/// Checks + normalizes, first problem throws ConfigException (field + what to put).
/// </summary>
internal static partial class ConfigValidator
{
    private static readonly string[] Days = { "mon", "tue", "wed", "thu", "fri", "sat", "sun" };

    /// <summary>
    /// Checks the config, lowercases enums, fills derived defaults.
    /// </summary>
    /// <param name="c">The config to check.</param>
    /// <param name="complete">False when a required value may be empty, because the environment has it.</param>
    public static void Validate(McWodConfig c, bool complete = true)
    {
        if (c.Servers.Count == 0)
        {
            throw new ConfigException("servers is missing, add one server with mac, ip and ssh.user");
        }

        if (c.Servers.Count > 1)
        {
            throw new ConfigException($"servers has {c.Servers.Count} entries, McWOD supports only one server for now");
        }

        Watcher(c);
        Server(c.Servers[0], complete);
        DuckDns(c, complete);
        Webhooks(c);
        Transfer(c.Transfer);
    }

    /// <summary>
    /// Returns whether the text is a MAC address of six hex pairs separated by colons or hyphens.
    /// </summary>
    /// <param name="mac">The text to check.</param>
    /// <returns>
    /// True when the text looks like a MAC address; otherwise, false.
    /// </returns>
    internal static bool IsMac(string mac)
    {
        var hex = mac.Replace(":", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        return hex.Length == 12 && hex.All(Uri.IsHexDigit);
    }

    [GeneratedRegex("^[a-zA-Z0-9][a-zA-Z0-9_.-]*$")]
    private static partial Regex ContainerName();

    [GeneratedRegex("^[a-zA-Z0-9_.-]+/[a-zA-Z0-9_.-]+$")]
    private static partial Regex RepoName();

    private static void Watcher(McWodConfig c)
    {
        Port("watcher.listen_port", c.Watcher.ListenPort);
        Port("web.port", c.Web.Port);
        c.Web.ReachableFrom = OneOf("web.reachable_from", c.Web.ReachableFrom, WebConfig.Localhost, WebConfig.Lan);
        if (c.Log.MaxSizeMb < 1)
        {
            throw new ConfigException($"log.max_size_mb is {c.Log.MaxSizeMb}, it has to be at least 1");
        }

        if (c.Log.Keep < 0)
        {
            throw new ConfigException($"log.keep is {c.Log.Keep}, it can't be negative");
        }

        if (!LogEvents.Levels.Contains(c.Log.Level))
        {
            throw new ConfigException($"log.level \"{c.Log.Level}\" is not known, use {string.Join(", ", LogEvents.Levels)}");
        }

        if (!IPAddress.TryParse(c.Watcher.ListenAddress, out _))
        {
            throw new ConfigException($"watcher.listen_address \"{c.Watcher.ListenAddress}\" is not an IP address, use 0.0.0.0 for all interfaces");
        }

        if (c.Watcher.RateLimit.MaxPerMinute < 1)
        {
            throw new ConfigException($"watcher.rate_limit.max_per_minute is {c.Watcher.RateLimit.MaxPerMinute}, it has to be at least 1");
        }

        // sun_path is 108 bytes incl. the terminating NUL
        var sockLen = System.Text.Encoding.UTF8.GetByteCount(c.Control.Socket);
        if (sockLen > 107)
        {
            throw new ConfigException($"control.socket is {sockLen} bytes long, a unix socket path can have at most 107, use a shorter one like /run/mcwod/mcwod.sock");
        }

        // goes into the release URL
        if (!RepoName().IsMatch(c.Update.Repo))
        {
            throw new ConfigException($"update.repo \"{c.Update.Repo}\" is not a GitHub repo like owner/name");
        }
    }

    private static void Transfer(TransferConfig t)
    {
        if (t.Host.Length > 0)
        {
            Port("transfer.port", t.Port);
        }

        foreach (var n in t.LocalNetworks)
        {
            if (!IsCidr(n))
            {
                throw new ConfigException($"transfer.local_networks entry \"{n}\" is not a CIDR network like 192.168.1.0/24");
            }
        }
    }

    private static void Server(ServerConfig s, bool complete)
    {
        const string p = "servers[0].";
        Host(p, s, complete);
        Wol(p, s.Wol);
        Timeouts(p, s.Timeouts);
        Motd(p, s.Motd);
        s.Look.Badge = OneOf(p + "look.badge", s.Look.Badge.Trim().ToLowerInvariant() switch { "true" => "symbols", "false" => "none", var v => v }, LookConfig.Badges);
        s.Look.IconSource = s.Look.IconSource.Trim().Length == 0 ? string.Empty : OneOf(p + "look.icon_source", s.Look.IconSource, LookConfig.IconSources);
        s.Look.BadgeCorner = OneOf(p + "look.badge_corner", s.Look.BadgeCorner, LookConfig.Corners);
        s.Look.MotdMode = OneOf(p + "look.motd_mode", s.Look.MotdMode, LookConfig.MotdModes);
        s.Sleep.Mode = OneOf(p + "sleep.mode", s.Sleep.Mode, "stop", "suspend");
        AtLeast1(p + "sleep.idle_minutes", s.Sleep.IdleMinutes);
        Disk(p, s.Disk);
        if (s.PowerWatts is < 0 or > 10000)
        {
            throw new ConfigException($"{p}power_watts is {s.PowerWatts}, it has to be 0 to 10000");
        }

        Schedules(p, s);
        Names(p + "wake_list", s.WakeList);
        Names(p + "wake_blacklist", s.WakeBlacklist);
    }

    private static void Names(string key, List<string> names)
    {
        foreach (var name in names)
        {
            if (!PlayerName.IsValid(name))
            {
                throw new ConfigException($"{key} entry \"{name}\" is not a Minecraft name (1-16 letters, digits, _)");
            }
        }
    }

    // mac, ip, port, container, ssh user
    private static void Host(string p, ServerConfig s, bool complete)
    {
        if (complete && s.Mac.Length == 0)
        {
            throw new ConfigException(p + "mac is missing, put the MAC of the server PC there, like AA:BB:CC:DD:EE:FF");
        }

        if (s.Mac.Length > 0 && !IsMac(s.Mac))
        {
            throw new ConfigException($"{p}mac \"{s.Mac}\" is not a MAC address, it needs 6 hex pairs like AA:BB:CC:DD:EE:FF");
        }

        if (complete && s.Ip.Length == 0)
        {
            throw new ConfigException(p + "ip is missing, put the LAN IP of the server PC there, like 192.168.1.50");
        }

        if (s.Ip.Length > 0 && !IPAddress.TryParse(s.Ip, out _))
        {
            throw new ConfigException($"{p}ip \"{s.Ip}\" is not an IP address");
        }

        Port(p + "mc_port", s.McPort);

        // goes into a remote shell command, so only what docker accepts
        if (!ContainerName().IsMatch(s.ContainerName))
        {
            throw new ConfigException($"{p}container_name \"{s.ContainerName}\" is not a docker container name, use letters, digits, _ . -");
        }

        if (complete && s.Ssh.User.Length == 0)
        {
            throw new ConfigException(p + "ssh.user is missing, put your login name on the server PC there");
        }

        Port(p + "ssh.port", s.Ssh.Port);
        s.Ssh.StrictHostKey = OneOf(p + "ssh.strict_host_key", s.Ssh.StrictHostKey, "accept-new", "yes", "no");
    }

    private static void Wol(string p, WolConfig w)
    {
        w.Mode = OneOf(p + "wol.mode", w.Mode, "broadcast", "unicast");
        if (w.Mode == "broadcast")
        {
            if (w.BroadcastAddress.Length == 0)
            {
                w.BroadcastAddress = "255.255.255.255";
            }
            else if (!IPAddress.TryParse(w.BroadcastAddress, out _))
            {
                throw new ConfigException($"{p}wol.broadcast_address \"{w.BroadcastAddress}\" is not an IP address");
            }
        }
    }

    private static void Timeouts(string p, TimeoutsConfig to)
    {
        AtLeast1(p + "timeouts.boot", to.Boot);
        AtLeast1(p + "timeouts.mc_ready", to.McReady);
        AtLeast1(p + "timeouts.boot_cooldown", to.BootCooldown);
        AtLeast1(p + "timeouts.boot_failure_backoff", to.BootFailureBackoff);
        if (to.BootMaxBackoff < to.BootFailureBackoff)
        {
            throw new ConfigException($"{p}timeouts.boot_max_backoff is {to.BootMaxBackoff}, it must not be below boot_failure_backoff ({to.BootFailureBackoff})");
        }
    }

    private static void Motd(string p, MotdConfig m)
    {
        if (m.MaxPlayers < 0)
        {
            throw new ConfigException($"{p}motd.max_players is {m.MaxPlayers}, it cannot be negative");
        }

        Json(p + "motd.sleeping", m.Sleeping);
        Json(p + "motd.online", m.Online);
        Json(p + "motd.starting", m.Starting);
        Json(p + "motd.login_wait", m.LoginWait);
        Json(p + "motd.wake_denied", m.WakeDenied);
        Json(p + "motd.forced_off", m.ForcedOff);
        Json(p + "motd.suspended", m.Suspended);
    }

    private static void Disk(string p, DiskConfig d)
    {
        if (d.MinPercent is < 0 or > 100)
        {
            throw new ConfigException($"{p}disk.min_percent is {d.MinPercent}, it has to be 0 to 100");
        }

        if (d.MinGb < 0)
        {
            throw new ConfigException($"{p}disk.min_gb is {d.MinGb}, it cannot be negative");
        }
    }

    private static void Schedules(string p, ServerConfig s)
    {
        for (var i = 0; i < s.Schedules.Count; i++)
        {
            Schedule($"{p}schedules[{i}].", s.Schedules[i]);
            var mode = s.Schedules[i].Mode;
            var first = s.Schedules.FindIndex(x => x.Mode == mode);
            if (first != i)
            {
                throw new ConfigException($"{p}schedules[{i}]: only one \"{mode}\" window per server allowed (already at schedules[{first}])");
            }
        }
    }

    private static void Schedule(string p, ScheduleConfig s)
    {
        s.Mode = OneOf(p + "mode", s.Mode, "on", "off");
        for (var i = 0; i < s.Days.Count; i++)
        {
            s.Days[i] = OneOf(p + "days", s.Days[i], Days);
        }

        Time(p + "from", s.From);
        Time(p + "to", s.To);
        if (s.From == s.To)
        {
            throw new ConfigException($"{p}from and to are both {s.From}, the window would be empty");
        }
    }

    private static void Webhooks(McWodConfig c)
    {
        for (var i = 0; i < c.Webhooks.Count; i++)
        {
            var w = c.Webhooks[i];
            var p = $"webhooks[{i}].";
            w.Format = OneOf(p + "format", w.Format, "discord", "ntfy", "json");
            w.Style = OneOf(p + "style", w.Style, "text", "unicode", "emoji");

            // never echo the url, it is a secret
            if (!Uri.TryCreate(w.Url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https"))
            {
                throw new ConfigException(p + "url is missing or not an http(s) url");
            }

            foreach (var e in w.Events.Where(e => !WebhookText.IsEvent(e)))
            {
                throw new ConfigException($"{p}events has \"{e}\", known events: {string.Join(", ", WebhookText.EventNames)}");
            }

            foreach (var n in w.Players.Where(n => !PlayerName.IsValid(n)))
            {
                throw new ConfigException($"{p}players has \"{n}\", not a Minecraft name (1-16 letters, digits, _)");
            }

            foreach (var f in w.Fields.Where(f => !WebhookText.AllFields.Contains(f)))
            {
                throw new ConfigException($"{p}fields has \"{f}\", known fields: {string.Join(", ", WebhookText.AllFields)}");
            }
        }
    }

    private static void DuckDns(McWodConfig c, bool complete)
    {
        var d = c.DuckDns;
        if (!d.Enabled)
        {
            return;
        }

        if (complete && (d.Domain.Length == 0 || d.Token.Length == 0))
        {
            throw new ConfigException("duckdns.domain or duckdns.token is missing, fill both or set duckdns.enabled: false");
        }

        if (d.Domain.Contains('.', StringComparison.Ordinal))
        {
            throw new ConfigException($"duckdns.domain \"{d.Domain}\" contains a dot, use only the subdomain without .duckdns.org");
        }

        AtLeast1("duckdns.update_interval_hours", d.UpdateIntervalHours);
    }

    private static void Port(string field, int port)
    {
        if (port is < 1 or > 65535)
        {
            throw new ConfigException($"{field} is {port}, it has to be between 1 and 65535");
        }
    }

    private static void AtLeast1(string field, int value)
    {
        if (value < 1)
        {
            throw new ConfigException($"{field} is {value}, it has to be at least 1");
        }
    }

    private static string OneOf(string field, string value, params string[] allowed)
    {
        var v = value.Trim().ToLowerInvariant();
        return Array.IndexOf(allowed, v) >= 0
            ? v
            : throw new ConfigException($"{field} is \"{value}\", it has to be one of: {string.Join(", ", allowed)}");
    }

    private static void Time(string field, string value)
    {
        if (!TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            throw new ConfigException($"{field} is \"{value}\", it has to look like 22:30 (HH:mm, 24h)");
        }
    }

    private static void Json(string field, string value)
    {
        try
        {
            using var doc = JsonDocument.Parse(value);
        }
        catch (JsonException)
        {
            throw new ConfigException($"{field} is not valid JSON, it has to look like {MotdConfig.DefaultLoginWait}");
        }
    }

    private static bool IsCidr(string s) => IPNetwork.TryParse(s, out _);
}
