using System.Net;
using System.Net.Sockets;
using McWod.Core;
using McWod.Core.Config;
using McWod.Host.Net;
using McWod.Minecraft.MinecraftProtocol;
using McWod.Power.Server;
using Microsoft.Extensions.Logging;

namespace McWod.Gate.Proxy;

/// <summary>
/// Hands a login on to the real server, either by transfer packet or by a byte-for-byte proxy.
/// </summary>
/// <param name="transfer">Transfer section with the public host and port to send players to, read per login.</param>
/// <param name="local">LAN ranges sent straight to the server.</param>
/// <param name="events">Sink for the proxy_forwarded and player_transferred events.</param>
/// <param name="log">Logger for forwards, transfers and failed dials.</param>
internal sealed partial class Forwarder(TransferConfig transfer, LocalNetworks local, ProxyEvents events, ILogger log)
{
    // 1.20.5..26.4.1; newer releases proxy until ids are checked, mojang shifts them
    private const int MinTransferProtocol = 766;
    private const int MaxTransferProtocol = 779;

    // server really there before we send anyone off
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Gets or sets the provider for whether the played world sends players on (its own switch). False means the connection is proxied.
    /// </summary>
    internal Func<bool> TransferOn { get; set; } = static () => false;

    /// <summary>
    /// Gets or sets the provider for whether the server has not restarted since accepts-transfers was set. While true, transfers are skipped.
    /// </summary>
    internal Func<bool> TransferWaits { get; set; } = static () => false;

    /// <summary>
    /// Gets or sets the provider for whether the server expects a PROXY protocol header in front of a proxied connection.
    /// </summary>
    internal Func<bool> ProxyProtocol { get; set; } = static () => false;

    /// <summary>
    /// Gets or sets the callback run when a login is passed on, proxied or transferred.
    /// </summary>
    internal Action LoginForwarded { get; set; } = static () => { };

    /// <summary>
    /// Gets or sets the callback run when a proxied login's connection is over.
    /// </summary>
    internal Action LoginEnded { get; set; } = static () => { };

    /// <summary>
    /// Transfers the client when the server is online, transfer is on and the client can take it.
    /// </summary>
    /// <param name="client">Client stream right after the handshake.</param>
    /// <param name="hs">The client's handshake, its protocol version must be transfer capable.</param>
    /// <param name="ep">Client address, null if unknown. LAN clients are sent straight to the server.</param>
    /// <param name="remote">Client text for the log.</param>
    /// <param name="server">The routed server, must be online.</param>
    /// <param name="ct">Shutdown token.</param>
    /// <returns>
    /// True when the login was handled, transferred or failed on the way; otherwise, false when it is not a transfer login and nothing has been read from the client.
    /// </returns>
    internal async Task<bool> TryTransferAsync(NetworkStream client, Handshake hs, IPEndPoint? ep, string remote, ServerInstance server, CancellationToken ct)
    {
        // clients outside the transfer range get proxied
        if (server.State != ServerState.Online || !TransferOn() || transfer.Host.Length == 0 || TransferWaits() || hs.ProtocolVersion is < MinTransferProtocol or > MaxTransferProtocol
            || !await PortProbe.IsOpenAsync(server.Config.Ip, server.Config.McPort, ProbeTimeout, ct).ConfigureAwait(false))
        {
            return false;
        }

        await TransferAsync(client, hs, ep, remote, server.Config, ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Proxies the connection byte for byte until either side hangs up.
    /// </summary>
    /// <param name="client">Client stream right after the handshake.</param>
    /// <param name="handshake">Raw handshake frame, replayed to the server first.</param>
    /// <param name="remote">Client text for the log.</param>
    /// <param name="dest">The routed server's config, gives IP and Minecraft port.</param>
    /// <param name="ct">Shutdown token, ends the session.</param>
    /// <returns>
    /// True when the session was forwarded; otherwise, false when the server is unreachable, nothing was sent yet and the caller answers itself.
    /// </returns>
    internal async Task<bool> TryForwardAsync(NetworkStream client, byte[] handshake, string remote, ServerConfig dest, CancellationToken ct)
    {
        var target = $"{dest.Ip}:{dest.McPort}";
        using var server = new Socket(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            using var t = ProxyIo.Timeout(ct);
            await server.ConnectAsync(dest.Ip, dest.McPort, t.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is SocketException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            LogDialFailed(log, target, remote, e.Message);
            return false;
        }

        LogForwarding(log, remote, target);
        events.Emit("proxy_forwarded", null);
        LoginForwarded();

        using var upstream = new NetworkStream(server, false);
        if (ProxyProtocol())
        {
            await upstream.WriteAsync(McWod.Minecraft.MinecraftProtocol.ProxyProtocol.Header(client.Socket.RemoteEndPoint, client.Socket.LocalEndPoint), ct).ConfigureAwait(false);
        }

        await upstream.WriteAsync(handshake, ct).ConfigureAwait(false);
        await Task.WhenAll(PipeAsync(client, upstream, ct), PipeAsync(upstream, client, ct)).ConfigureAwait(false);
        LoginEnded();
        LogClosed(log, remote);

        return true;
    }

    // copy until EOF, then half-close so the peer sees it
    private static async Task PipeAsync(NetworkStream from, NetworkStream to, CancellationToken ct)
    {
        try
        {
            await from.CopyToAsync(to, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or OperationCanceledException)
        {
            // reset or shutdown, the other direction ends too
        }
        finally
        {
            try
            {
                to.Socket.Shutdown(SocketShutdown.Send);
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "forwarding {Remote} to {Target}")]
    private static partial void LogForwarding(ILogger logger, string remote, string target);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Remote}: transferring \"{Name}\" to {Host}:{Port}")]
    private static partial void LogTransfer(ILogger logger, string remote, string name, string host, int port);

    [LoggerMessage(Level = LogLevel.Information, Message = "connection from {Remote} closed")]
    private static partial void LogClosed(ILogger logger, string remote);

    [LoggerMessage(Level = LogLevel.Warning, Message = "cannot reach {Target} for {Remote}: {Error}")]
    private static partial void LogDialFailed(ILogger logger, string target, string remote, string error);

    // login start -> success -> wait for ack (client now in configuration) -> transfer; LAN clients go straight to the server
    private async Task TransferAsync(NetworkStream client, Handshake hs, IPEndPoint? ep, string remote, ServerConfig target, CancellationToken ct)
    {
        using var t = ProxyIo.Timeout(ct);
        var frame = await Wire.ReadFrameAsync(client, Wire.MaxClientPacket, t.Token).ConfigureAwait(false);
        if (frame is null || Packets.TryParseLoginStart(frame, hs.ProtocolVersion, out var name, out var uuid) != ParseResult.Ok)
        {
            return;
        }

        await client.WriteAsync(Packets.LoginSuccess(uuid, name, hs.ProtocolVersion), t.Token).ConfigureAwait(false);
        var ack = await Wire.ReadFrameAsync(client, Wire.MaxClientPacket, t.Token).ConfigureAwait(false);
        if (ack is null || !Packets.IsLoginAcknowledged(ack))
        {
            return;
        }

        var (host, port) = ep is not null && local.Contains(ep.Address) ? (target.Ip, target.McPort) : (transfer.Host, transfer.Port);
        var shown = ProxyIo.Clean(name);
        LogTransfer(log, remote, shown, host, port);
        events.Emit("player_transferred", ep?.Address, shown, host: $"{host}:{port}");
        await client.WriteAsync(Packets.Transfer(host, port, hs.ProtocolVersion), t.Token).ConfigureAwait(false);
        LoginForwarded();
        await ProxyIo.DrainAsync(client, ct).ConfigureAwait(false);
    }
}
