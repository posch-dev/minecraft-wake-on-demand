using System.Net;
using System.Net.Sockets;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Host.Net;
using McWod.Look;
using McWod.Minecraft.MinecraftProtocol;
using McWod.Power.Server;
using Microsoft.Extensions.Logging;

namespace McWod.Gate.Proxy;

/// <summary>
/// Handles one client: handshake, then sleep MOTD, wake and kick, or forward.
/// </summary>
public sealed partial class ConnectionHandler
{
    private readonly StatusIcons _icons;
    private readonly WatcherConfig _watcher;
    private readonly DuckDnsConfig _duck;
    private readonly ServerRouter _router;
    private readonly ILogger<ConnectionHandler> _log;
    private readonly LocalNetworks _local;
    private readonly RateLimiter? _limiter;
    private readonly ProxyEvents _events;
    private readonly StatusResponder _status;
    private readonly LoginGate _login;
    private readonly Forwarder _forward;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectionHandler"/> class.
    /// </summary>
    /// <param name="watcher">Hostname filter and rate limit, read per connection.</param>
    /// <param name="duck">DuckDNS section, its name is allowed when the list is empty.</param>
    /// <param name="transfer">Transfer target and LAN ranges.</param>
    /// <param name="router">Picks the server a handshake is meant for.</param>
    /// <param name="time">Clock for the per-IP rate limit window.</param>
    /// <param name="log">Logger for dropped connections and rate limit warnings.</param>
    /// <param name="defaultIcon">Minecraft icon for a server list entry without own icon.</param>
    public ConnectionHandler(WatcherConfig watcher, DuckDnsConfig duck, TransferConfig transfer, ServerRouter router, TimeProvider time, ILogger<ConnectionHandler> log, DefaultIcon? defaultIcon = null)
    {
        _icons = new StatusIcons(defaultIcon);
        _watcher = watcher;
        _duck = duck;
        _router = router;
        _log = log;
        _local = new LocalNetworks(transfer.LocalNetworks);
        _limiter = watcher.RateLimit.Enabled ? new RateLimiter(time) : null;
        _events = new ProxyEvents(time, () => Notable is null ? null : e => Notable?.Invoke(this, e));
        var kicker = new Kicker(() => MotdValues());
        _status = new StatusResponder(_icons, k => WorldOwn(k), () => MotdValues());
        _login = new LoginGate(kicker, _events, log);
        _forward = new Forwarder(transfer, _local, _events, log);
    }

    /// <summary>
    /// Raised for notable connection events.
    /// </summary>
    /// <remarks>
    /// The names are wake_denied_list, wake_denied_schedule, hostname_blocked, ip_rate_limited, player_transferred and proxy_forwarded.
    /// </remarks>
    public event EventHandler<WebhookEvent>? Notable;

    /// <summary>
    /// Sets the provider of the picture file of the played world item, used as server list icon. The provider returns null when there is none.
    /// </summary>
    public Func<string?> WorldIconFile { set => _icons.WorldFile = value; }

    /// <summary>
    /// Gets or sets the provider for whether the played world sends players on to the server (its own switch). False means players stay on the proxy.
    /// </summary>
    public Func<bool> TransferOn { get => _forward.TransferOn; set => _forward.TransferOn = value; }

    /// <summary>
    /// Gets or sets the provider for whether the server expects a PROXY protocol header on each connection (Paper behind the proxy).
    /// </summary>
    public Func<bool> ProxyProtocol { get => _forward.ProxyProtocol; set => _forward.ProxyProtocol = value; }

    /// <summary>
    /// Gets or sets the callback run when a login is passed on to the real server, proxied or transferred.
    /// </summary>
    public Action LoginForwarded { get => _forward.LoginForwarded; set => _forward.LoginForwarded = value; }

    /// <summary>
    /// Gets or sets the callback run when a proxied login's connection is over. A transferred player leaves unseen, so it does not fire for them.
    /// </summary>
    public Action LoginEnded { get => _forward.LoginEnded; set => _forward.LoginEnded = value; }

    /// <summary>
    /// Gets or sets the provider for whether the server has not restarted since accepts-transfers was set. While true, players stay on the proxy.
    /// </summary>
    public Func<bool> TransferWaits { get => _forward.TransferWaits; set => _forward.TransferWaits = value; }

    /// <summary>
    /// Gets or sets the lookup of the played world's own look value (form id to value). It returns null to use the master value.
    /// </summary>
    public Func<string, string?> WorldOwn { get; set; } = static _ => null;

    /// <summary>
    /// Gets or sets the async provider for whether the server runs online-mode. If so, waking needs a Mojang-verified name.
    /// </summary>
    public Func<CancellationToken, Task<bool>> OnlineMode { get => _login.OnlineMode; set => _login.OnlineMode = value; }

    /// <summary>
    /// Gets or sets the Mojang session server client used to verify names of online-mode logins.
    /// </summary>
    public MojangSession Session { get => _login.Session; set => _login.Session = value; }

    /// <summary>
    /// Gets or sets the provider of the {variables} values filled into MOTD and kick texts. It runs per ping and kick, so it must not block.
    /// </summary>
    public Func<IReadOnlyDictionary<string, string>> MotdValues { get; set; } = static () => new Dictionary<string, string>();

    /// <summary>
    /// Handles one client until it or the server hangs up: rate limit, hostname filter, then status, transfer, proxy or wake.
    /// </summary>
    /// <param name="client">Accepted client socket, not disposed here.</param>
    /// <param name="ct">Shutdown token, also ends forwarded sessions.</param>
    /// <returns>
    /// A task that completes when the connection is over.
    /// </returns>
    public async Task HandleAsync(Socket client, CancellationToken ct)
    {
        var remote = client.RemoteEndPoint?.ToString() ?? "?";
        if (_limiter is not null && client.RemoteEndPoint is IPEndPoint ep)
        {
            var max = _watcher.RateLimit.MaxPerMinute;
            var n = _limiter.Hit(ep.Address);
            if (n > max)
            {
                if (n == max + 1)
                {
                    LogRateLimited(_log, ep.Address.ToString(), max);
                    _events.Emit("ip_rate_limited", ep.Address);
                }

                return;
            }
        }

        using var stream = new NetworkStream(client, false);
        byte[]? frame;
        using (var t = ProxyIo.Timeout(ct))
        {
            frame = await Wire.ReadFirstFrameAsync(stream, Wire.MaxClientPacket, t.Token).ConfigureAwait(false);
        }

        // garbage = scanner, close without a word
        if (frame is null || Handshake.TryParse(frame, out var hs) != ParseResult.Ok || hs is null)
        {
            return;
        }

        if (!HostnameAllowed(hs.ServerAddress, client.RemoteEndPoint as IPEndPoint))
        {
            return;
        }

        var server = _router.Route(hs);
        switch (hs.NextState)
        {
            case 1:
                await _status.RespondAsync(stream, hs, server, ct).ConfigureAwait(false);
                break;
            case 2:
            case 3:
                await LoginAsync(stream, frame, hs, client.RemoteEndPoint as IPEndPoint, remote, server, ct).ConfigureAwait(false);
                break;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "rate limit: {Ip} over {Max} connections/min, dropping for the rest of the minute")]
    private static partial void LogRateLimited(ILogger logger, string ip, int max);

    [LoggerMessage(Level = LogLevel.Information, Message = "dropping {Remote}: hostname \"{Host}\" not allowed")]
    private static partial void LogHostDropped(ILogger logger, string remote, string host);

    // empty list = off, DuckDNS on = its name (never saved in config.yml); LAN clients skip it
    private bool HostnameAllowed(string address, IPEndPoint? remote)
    {
        var allowed = _watcher.AllowedHostnames;
        if (allowed.Count == 0 && _duck.Enabled)
        {
            allowed = [_duck.Domain + ".duckdns.org"];
        }

        if (allowed.Count == 0 || (remote is not null && _local.Contains(remote.Address)))
        {
            return true;
        }

        // forge appends "\0FML..\0", SRV lookups may leave a trailing dot
        var host = address.Split('\0')[0].TrimEnd('.');
        if (allowed.Any(a => string.Equals(a, host, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var who = remote?.ToString() ?? "?";
        var shown = ProxyIo.Clean(address.Split('\0')[0]);
        LogHostDropped(_log, who, shown);
        _events.Emit("hostname_blocked", remote?.Address, host: shown);
        return false;
    }

    // transfer, else proxy while online, else the wake path
    private async Task LoginAsync(NetworkStream client, byte[] handshake, Handshake hs, IPEndPoint? ep, string remote, ServerInstance server, CancellationToken ct)
    {
        if (await _forward.TryTransferAsync(client, hs, ep, remote, server, ct).ConfigureAwait(false))
        {
            return;
        }

        if (server.State == ServerState.Online && await _forward.TryForwardAsync(client, handshake, remote, server.Config, ct).ConfigureAwait(false))
        {
            return;
        }

        await _login.WakeAsync(client, hs, ep, remote, server, ct).ConfigureAwait(false);
    }
}
