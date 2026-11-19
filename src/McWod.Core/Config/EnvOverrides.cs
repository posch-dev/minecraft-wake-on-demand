using System.Globalization;

namespace McWod.Core.Config;

/// <summary>
/// Lets MCWOD_ environment variables override the matching settings of config.yml, so secrets can stay out of the file.
/// </summary>
internal static class EnvOverrides
{
    /// <summary>
    /// Name = MCWOD_ + yaml path in caps, dots as _. "server" means servers[0]. Lists: comma/space separated.
    /// </summary>
    private static readonly (string Name, Action<McWodConfig, string> Set)[] Table =
    {
        ("MCWOD_WATCHER_LISTEN_ADDRESS", (c, v) => c.Watcher.ListenAddress = v),
        ("MCWOD_WATCHER_LISTEN_PORT", (c, v) => c.Watcher.ListenPort = Int(v, "MCWOD_WATCHER_LISTEN_PORT")),
        ("MCWOD_WATCHER_ALLOWED_HOSTNAMES", (c, v) => c.Watcher.AllowedHostnames = Split(v)),
        ("MCWOD_WATCHER_RATE_LIMIT_ENABLED", (c, v) => c.Watcher.RateLimit.Enabled = Bool(v, "MCWOD_WATCHER_RATE_LIMIT_ENABLED")),
        ("MCWOD_WATCHER_RATE_LIMIT_MAX_PER_MINUTE", (c, v) => c.Watcher.RateLimit.MaxPerMinute = Int(v, "MCWOD_WATCHER_RATE_LIMIT_MAX_PER_MINUTE")),
        ("MCWOD_SERVER_NAME", (c, v) => c.Servers[0].Name = v),
        ("MCWOD_SERVER_MAC", (c, v) => c.Servers[0].Mac = v),
        ("MCWOD_SERVER_IP", (c, v) => c.Servers[0].Ip = v),
        ("MCWOD_SERVER_MC_PORT", (c, v) => c.Servers[0].McPort = Int(v, "MCWOD_SERVER_MC_PORT")),
        ("MCWOD_SERVER_CONTAINER_NAME", (c, v) => c.Servers[0].ContainerName = v),
        ("MCWOD_SERVER_SSH_USER", (c, v) => c.Servers[0].Ssh.User = v),
        ("MCWOD_SERVER_SSH_KEY_PATH", (c, v) => c.Servers[0].Ssh.KeyPath = v),
        ("MCWOD_SERVER_SSH_STRICT_HOST_KEY", (c, v) => c.Servers[0].Ssh.StrictHostKey = v),
        ("MCWOD_SERVER_SSH_KNOWN_HOSTS", (c, v) => c.Servers[0].Ssh.KnownHosts = v),
        ("MCWOD_SERVER_WOL_MODE", (c, v) => c.Servers[0].Wol.Mode = v),
        ("MCWOD_SERVER_WOL_BROADCAST_ADDRESS", (c, v) => c.Servers[0].Wol.BroadcastAddress = v),
        ("MCWOD_SERVER_TIMEOUTS_BOOT", (c, v) => c.Servers[0].Timeouts.Boot = Int(v, "MCWOD_SERVER_TIMEOUTS_BOOT")),
        ("MCWOD_SERVER_TIMEOUTS_MC_READY", (c, v) => c.Servers[0].Timeouts.McReady = Int(v, "MCWOD_SERVER_TIMEOUTS_MC_READY")),
        ("MCWOD_SERVER_TIMEOUTS_BOOT_COOLDOWN", (c, v) => c.Servers[0].Timeouts.BootCooldown = Int(v, "MCWOD_SERVER_TIMEOUTS_BOOT_COOLDOWN")),
        ("MCWOD_SERVER_TIMEOUTS_BOOT_FAILURE_BACKOFF", (c, v) => c.Servers[0].Timeouts.BootFailureBackoff = Int(v, "MCWOD_SERVER_TIMEOUTS_BOOT_FAILURE_BACKOFF")),
        ("MCWOD_SERVER_TIMEOUTS_BOOT_MAX_BACKOFF", (c, v) => c.Servers[0].Timeouts.BootMaxBackoff = Int(v, "MCWOD_SERVER_TIMEOUTS_BOOT_MAX_BACKOFF")),
        ("MCWOD_SERVER_MOTD_MAX_PLAYERS", (c, v) => c.Servers[0].Motd.MaxPlayers = Int(v, "MCWOD_SERVER_MOTD_MAX_PLAYERS")),
        ("MCWOD_SERVER_SLEEP_ENABLED", (c, v) => c.Servers[0].Sleep.Enabled = Bool(v, "MCWOD_SERVER_SLEEP_ENABLED")),
        ("MCWOD_SERVER_SLEEP_MODE", (c, v) => c.Servers[0].Sleep.Mode = v),
        ("MCWOD_SERVER_SLEEP_IDLE_MINUTES", (c, v) => c.Servers[0].Sleep.IdleMinutes = Int(v, "MCWOD_SERVER_SLEEP_IDLE_MINUTES")),
        ("MCWOD_SERVER_SLEEP_WAIT_FOR_BACKUP", (c, v) => c.Servers[0].Sleep.WaitForBackup = Bool(v, "MCWOD_SERVER_SLEEP_WAIT_FOR_BACKUP")),
        ("MCWOD_SERVER_WAKE_LIST", (c, v) => c.Servers[0].WakeList = Split(v)),
        ("MCWOD_SERVER_WAKE_BLACKLIST", (c, v) => c.Servers[0].WakeBlacklist = Split(v)),
        ("MCWOD_DUCKDNS_ENABLED", (c, v) => c.DuckDns.Enabled = Bool(v, "MCWOD_DUCKDNS_ENABLED")),
        ("MCWOD_DUCKDNS_DOMAIN", (c, v) => c.DuckDns.Domain = v),
        ("MCWOD_DUCKDNS_TOKEN", (c, v) => c.DuckDns.Token = v),
        ("MCWOD_DUCKDNS_UPDATE_INTERVAL_HOURS", (c, v) => c.DuckDns.UpdateIntervalHours = Int(v, "MCWOD_DUCKDNS_UPDATE_INTERVAL_HOURS")),
        ("MCWOD_TRANSFER_HOST", (c, v) => c.Transfer.Host = v),
        ("MCWOD_TRANSFER_PORT", (c, v) => c.Transfer.Port = Int(v, "MCWOD_TRANSFER_PORT")),
        ("MCWOD_TRANSFER_LOCAL_NETWORKS", (c, v) => c.Transfer.LocalNetworks = Split(v)),
        ("MCWOD_CONTROL_SOCKET", (c, v) => c.Control.Socket = v),
        ("MCWOD_LOG_FILE", (c, v) => c.Log.File = v),
        ("MCWOD_LOG_MAX_SIZE_MB", (c, v) => c.Log.MaxSizeMb = Int(v, "MCWOD_LOG_MAX_SIZE_MB")),
        ("MCWOD_LOG_KEEP", (c, v) => c.Log.Keep = Int(v, "MCWOD_LOG_KEEP")),
        ("MCWOD_LOG_LEVEL", (c, v) => c.Log.Level = v),
        ("MCWOD_WEB_PORT", (c, v) => c.Web.Port = Int(v, "MCWOD_WEB_PORT")),
        ("MCWOD_WEB_REACHABLE_FROM", (c, v) => c.Web.ReachableFrom = v),
        ("MCWOD_WEB_REQUIRE_PASSWORD", (c, v) => c.Web.RequirePassword = Bool(v, "MCWOD_WEB_REQUIRE_PASSWORD")),
    };

    private static readonly char[] Separators = { ',', ' ', '\t', '\n' };

    /// <summary>
    /// Applies every set var, bad number/bool throws naming the var.
    /// </summary>
    /// <param name="config">The config to patch.</param>
    /// <param name="env">The environment lookup, which returns null for a variable that is not set.</param>
    public static void Apply(McWodConfig config, Func<string, string?> env)
    {
        foreach (var (name, set) in Table)
        {
            var value = env(name);
            if (value is null)
            {
                continue;
            }

            // env alone can describe the one server
            if (name.StartsWith("MCWOD_SERVER_", StringComparison.Ordinal) && config.Servers.Count == 0)
            {
                config.Servers.Add(new ServerConfig());
            }

            set(config, value);
        }
    }

    private static int Int(string value, string name) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
            ? n
            : throw new ConfigException($"{name} is \"{value}\", it has to be a whole number");

    private static bool Bool(string value, string name) =>
        bool.TryParse(value, out var b)
            ? b
            : throw new ConfigException($"{name} is \"{value}\", it has to be true or false");

    private static List<string> Split(string value) =>
        value.Split(Separators, StringSplitOptions.RemoveEmptyEntries).ToList();
}
