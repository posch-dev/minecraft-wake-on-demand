using System.Text.Json;
using McWod.Core;
using McWod.Core.Config;
using McWod.Minecraft.Server;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Server;

/// <summary>
/// Status ping that learns the real Minecraft version and keeps it in a cache file.
/// </summary>
internal sealed class VersionCheck
{
    private readonly ServerConfig _cfg;
    private readonly IServerNetwork _net;
    private readonly ILogger _log;
    private readonly string? _path;
    private readonly Lock _lock = new();
    private ServerVersion? _version;

    /// <summary>
    /// Initializes a new instance of the <see cref="VersionCheck"/> class and loads the version cache.
    /// </summary>
    /// <param name="cfg">The server config, used only for its name in log messages.</param>
    /// <param name="net">The network access for the status ping.</param>
    /// <param name="log">The logger for this part's state and failure messages.</param>
    /// <param name="path">The JSON file for the learned version, or null to keep it in memory only.</param>
    public VersionCheck(ServerConfig cfg, IServerNetwork net, ILogger log, string? path)
    {
        _cfg = cfg;
        _net = net;
        _log = log;
        _path = path;
        Load();
    }

    /// <summary>
    /// Gets the last seen real Minecraft version, null = never seen.
    /// </summary>
    public ServerVersion? Current
    {
        get
        {
            lock (_lock)
            {
                return _version;
            }
        }
    }

    /// <summary>
    /// Pings Minecraft and learns the version it shows.
    /// </summary>
    /// <returns>
    /// A task with true when Minecraft answers; otherwise, false.
    /// </returns>
    public async Task<bool> PingAsync()
    {
        var v = await _net.PingStatusAsync().ConfigureAwait(false);
        if (v is null)
        {
            return false;
        }

        if (v.Name.Length > 0 && v.Protocol != 0)
        {
            Learn(v);
        }

        return true;
    }

    private void Learn(ServerVersion v)
    {
        lock (_lock)
        {
            if (v == _version)
            {
                return;
            }

            _version = v;
        }

        ServerLog.LogVersion(_log, _cfg.Name, v.Name, v.Protocol);
        if (_path is null)
        {
            return;
        }

        try
        {
            OwnerOnlyFile.Replace(_path, JsonSerializer.Serialize(v, ServerVersionJsonContext.Default.ServerVersion));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ServerLog.LogVersionCache(_log, _cfg.Name, _path, e.Message);
        }
    }

    private void Load()
    {
        if (_path is null || !File.Exists(_path))
        {
            return;
        }

        try
        {
            var v = JsonSerializer.Deserialize(File.ReadAllText(_path), ServerVersionJsonContext.Default.ServerVersion);
            if (v is { Name.Length: > 0, Protocol: not 0 })
            {
                _version = v;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            ServerLog.LogVersionCache(_log, _cfg.Name, _path, e.Message);
        }
    }
}
