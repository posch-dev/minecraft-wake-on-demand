using McWod.Core.Events;
using Microsoft.Extensions.Logging;

namespace McWod.Core.Config;

/// <summary>
/// Hot reload: re-reads config.yml, swaps the live fields, reports changed settings and the ones that need a restart.
/// </summary>
public sealed partial class ConfigReloader : IDisposable
{
    private readonly string _path;
    private readonly McWodConfig _live;
    private readonly ILogger _log;
    private readonly Lock _lock = new();
    private FileSystemWatcher? _fsw;
    private Timer? _debounce;
    private Dictionary<string, string> _seen;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigReloader"/> class. Takes the config file path and the live config that reloads are applied to.
    /// </summary>
    /// <param name="path">The path of config.yml.</param>
    /// <param name="live">The config that the components already hold, which is patched in place.</param>
    /// <param name="log">The logger that receives the messages.</param>
    public ConfigReloader(string path, McWodConfig live, ILogger log)
    {
        _path = Path.GetFullPath(path);
        _live = live;
        _log = log;
        _seen = SettingChanges.Flatten(live);
    }

    /// <summary>
    /// Setting_changed, config_reloaded, config_rejected for the McWOD log.
    /// </summary>
    public event EventHandler<WebhookEvent>? Notable;

    /// <summary>
    /// A reload went through, the live config has the new values (webhook targets pick theirs up here).
    /// </summary>
    public event Action<McWodConfig>? Applied;

    /// <summary>
    /// Fields that only count after a restart, changed between the two.
    /// </summary>
    /// <param name="a">The current config.</param>
    /// <param name="b">The new config.</param>
    /// <returns>
    /// The YAML paths of the changed fields that need a restart.
    /// </returns>
    public static List<string> RestartFields(McWodConfig a, McWodConfig b)
    {
        var diff = new List<string>();
        void Cmp(string name, params (object? X, object? Y)[] pairs)
        {
            if (pairs.Any(p => !Equals(p.X, p.Y)))
            {
                diff.Add(name);
            }
        }

        var (w, v) = (a.Watcher, b.Watcher);
        Cmp("watcher.listen_address", (w.ListenAddress, v.ListenAddress));
        Cmp("watcher.listen_port", (w.ListenPort, v.ListenPort));
        Cmp("watcher.rate_limit.enabled", (w.RateLimit.Enabled, v.RateLimit.Enabled));
        Cmp("config_version", (a.ConfigVersion, b.ConfigVersion));
        Cmp("update.repo", (a.Update.Repo, b.Update.Repo));
        Cmp("control.socket", (a.Control.Socket, b.Control.Socket));
        Cmp("web", (a.Web.Port, b.Web.Port), (a.Web.ReachableFrom, b.Web.ReachableFrom));
        Cmp("log", (a.Log.File, b.Log.File), (a.Log.MaxSizeMb, b.Log.MaxSizeMb), (a.Log.Keep, b.Log.Keep));
        var (d, e) = (a.DuckDns, b.DuckDns);
        Cmp("duckdns", (d.Enabled, e.Enabled), (d.Domain, e.Domain), (d.Token, e.Token), (d.UpdateIntervalHours, e.UpdateIntervalHours));
        Cmp("transfer.local_networks", (string.Join(',', a.Transfer.LocalNetworks), string.Join(',', b.Transfer.LocalNetworks)));
        var (s, t) = (a.Servers[0], b.Servers[0]);
        Cmp("servers[0].name", (s.Name, t.Name));
        Cmp("servers[0].mac", (s.Mac, t.Mac));
        Cmp("servers[0].ip", (s.Ip, t.Ip));
        Cmp("servers[0].mc_port", (s.McPort, t.McPort));
        Cmp("servers[0].container_name", (s.ContainerName, t.ContainerName));
        Cmp("servers[0].wol", (s.Wol.Mode, t.Wol.Mode), (s.Wol.BroadcastAddress, t.Wol.BroadcastAddress));
        var (x, y) = (s.Ssh, t.Ssh);
        Cmp("servers[0].ssh", (x.User, y.User), (x.Port, y.Port), (x.KeyPath, y.KeyPath), (x.StrictHostKey, y.StrictHostKey), (x.KnownHosts, y.KnownHosts));
        Cmp("servers[0].motd.max_players", (s.Motd.MaxPlayers, t.Motd.MaxPlayers));
        return diff;
    }

    /// <summary>
    /// Copies the settings that can change while the service runs from one config to another: host names, rate limit, transfer target, timeouts, power draw, texts, sleep, schedules, wake list, disk limits, webhooks and log level.
    /// </summary>
    /// <param name="to">The config that the components hold.</param>
    /// <param name="from">The freshly loaded config.</param>
    public static void ApplyLive(McWodConfig to, McWodConfig from)
    {
        to.Watcher.AllowedHostnames = from.Watcher.AllowedHostnames;
        to.Watcher.RateLimit.MaxPerMinute = from.Watcher.RateLimit.MaxPerMinute;
        to.Transfer.Host = from.Transfer.Host;
        to.Transfer.Port = from.Transfer.Port;
        var (s, t) = (to.Servers[0], from.Servers[0]);
        s.Timeouts = t.Timeouts;
        s.PowerWatts = t.PowerWatts;
        s.Motd = t.Motd;
        s.Look = t.Look;
        s.Sleep = t.Sleep;
        s.Schedules = t.Schedules;
        s.WakeList = t.WakeList;
        s.WakeBlacklist = t.WakeBlacklist;
        to.Webhooks = from.Webhooks;

        to.Log.Level = from.Log.Level;
        to.Web.RequirePassword = from.Web.RequirePassword;
        to.Update.Auto = from.Update.Auto;

        // DiskMonitor holds this object, copy the values
        s.Disk.MinPercent = t.Disk.MinPercent;
        s.Disk.MinGb = t.Disk.MinGb;
    }

    /// <summary>
    /// Reads the file once and applies the live settings. Returns false when the file is invalid, in which case the old config stays.
    /// </summary>
    /// <returns>
    /// True when the new config was applied; otherwise, false.
    /// </returns>
    public bool Reload()
    {
        lock (_lock)
        {
            McWodConfig fresh;
            try
            {
                fresh = ConfigLoader.Load(_path, log: _log);
            }
            catch (ConfigException e)
            {
                LogRejected(_log, e.Message);
                Note("config_rejected", e.Message);
                return false;
            }

            // the live config only gets the live fields, so diff against the last file
            var now = SettingChanges.Flatten(fresh);
            var source = ConfigFile.SourceOf(_path);
            foreach (var change in SettingChanges.Diff(_seen, now))
            {
                Note("setting_changed", change, source);
            }

            _seen = now;
            var restart = RestartFields(_live, fresh);
            ApplyLive(_live, fresh);
            Applied?.Invoke(_live);
            LogReloaded(_log);
            if (restart.Count > 0)
            {
                LogNeedsRestart(_log, string.Join(", ", restart));
            }

            Note("config_reloaded", restart.Count > 0 ? string.Join(", ", restart) : null);
            return true;
        }
    }

    /// <summary>
    /// Watches the file, editors write in bursts so it waits 500 ms.
    /// </summary>
    public void Watch()
    {
        _debounce = new Timer(_ => Reload());

        // watch the folder: editors replace the file (rename), a file watch would lose it
        _fsw = new FileSystemWatcher(Path.GetDirectoryName(_path)!, Path.GetFileName(_path))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime,
            EnableRaisingEvents = true,
        };
        void Kick(object? o, FileSystemEventArgs e) => _debounce.Change(500, Timeout.Infinite);
        _fsw.Changed += Kick;
        _fsw.Created += Kick;
        _fsw.Renamed += (o, e) => Kick(o, e);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _fsw?.Dispose();
        _debounce?.Dispose();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Config reload rejected, keeping the old one: {Reason}")]
    private static partial void LogRejected(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Config reloaded")]
    private static partial void LogReloaded(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Changed but needs a restart to count: {Fields}")]
    private static partial void LogNeedsRestart(ILogger logger, string fields);

    private void Note(string name, string? reason, string? who = null) =>
        Notable?.Invoke(this, new WebhookEvent { Name = name, Reason = reason, Who = who });
}
