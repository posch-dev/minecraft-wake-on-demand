using McWod.Core.Config;
using McWod.Core.Net;
using McWod.Host.Net;
using McWod.Minecraft.Server;

namespace McWod.Power.Server;

/// <summary>
/// Real WoL, SSH port probe and Minecraft status ping for one server.
/// </summary>
public sealed class ServerNetwork : IServerNetwork
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(3);
    private readonly ServerConfig _cfg;
    private readonly int _sshPort;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerNetwork"/> class.
    /// </summary>
    /// <param name="cfg">The validated server config.</param>
    /// <param name="sshPort">The SSH port to probe, or null to use the port from the config, the same one the SSH runner uses.</param>
    public ServerNetwork(ServerConfig cfg, int? sshPort = null)
    {
        _cfg = cfg;
        _sshPort = sshPort ?? cfg.Ssh.Port;
    }

    /// <summary>
    /// Gets or sets a callback telling whether the server runs with the PROXY protocol, so its pings must carry a header.
    /// </summary>
    public Func<bool> ProxyProtocol { get; set; } = static () => false;

    /// <inheritdoc/>
    public Task SendWakeAsync(CancellationToken ct = default)
    {
        var broadcast = _cfg.Wol.Mode == "broadcast";
        return WakeOnLan.SendAsync(_cfg.Mac, broadcast ? _cfg.Wol.BroadcastAddress : _cfg.Ip, broadcast, ct: ct);
    }

    /// <inheritdoc/>
    public Task<bool> IsHostUpAsync(CancellationToken ct = default) =>
        PortProbe.IsOpenAsync(_cfg.Ip, _sshPort, ProbeTimeout, ct);

    /// <inheritdoc/>
    public Task<ServerVersion?> PingStatusAsync(CancellationToken ct = default) =>
        StatusProbe.PingAsync(_cfg.Ip, _cfg.McPort, ProbeTimeout, ProxyProtocol(), ct);

    /// <inheritdoc/>
    public Task<string?> FetchStatusJsonAsync(CancellationToken ct = default) =>
        StatusProbe.FetchJsonAsync(_cfg.Ip, _cfg.McPort, ProbeTimeout, ProxyProtocol(), ct);
}
