using System.Net.Sockets;
using McWod.Core;
using McWod.Core.Look;
using McWod.Look;
using McWod.Minecraft.MinecraftProtocol;
using McWod.Power.Server;

namespace McWod.Gate.Proxy;

/// <summary>
/// Answers the server list ping with the sleep, waking or live MOTD, an icon and the pong.
/// </summary>
/// <param name="icons">Source of the server list icons per state.</param>
/// <param name="worldOwn">Lookup of the played world's own look value (form id to value), returns null to use the master value.</param>
/// <param name="values">Provider of the {variables} values filled into the MOTD.</param>
internal sealed class StatusResponder(StatusIcons icons, Func<string, string?> worldOwn, Func<IReadOnlyDictionary<string, string>> values)
{
    // shown when no server version is learned yet
    private const string FallbackVersionName = "McWOD";

    /// <summary>
    /// Gives the end text for the suspended MOTD, only while the server is asleep.
    /// </summary>
    /// <param name="server">The routed server.</param>
    /// <returns>
    /// The end text, or null when not suspended or not asleep.
    /// </returns>
    internal static string? SuspendedUntil(ServerInstance server) =>
        server.State == ServerState.Asleep ? server.WakeSuspension.UntilText() : null;

    /// <summary>
    /// Answers the status request and the ping that follows, or just a lone ping.
    /// </summary>
    /// <param name="client">Client stream right after the handshake.</param>
    /// <param name="hs">The client's handshake, its protocol version is echoed when no server version is known.</param>
    /// <param name="server">The routed server whose state picks the MOTD.</param>
    /// <param name="ct">Shutdown token.</param>
    /// <returns>
    /// A task that completes when the pong is sent or the client gave up.
    /// </returns>
    internal async Task RespondAsync(NetworkStream client, Handshake hs, ServerInstance server, CancellationToken ct)
    {
        using var t = ProxyIo.Timeout(ct);
        var request = await Wire.ReadFrameAsync(client, Wire.MaxClientPacket, t.Token).ConfigureAwait(false);
        if (request is null || Packets.TryReadId(request, out var id, out _) != ParseResult.Ok || id > 1)
        {
            return;
        }

        // ping w/o status request is legal, just pong
        if (id == 1)
        {
            if (Packets.TryParsePing(request, out var early) == ParseResult.Ok)
            {
                await client.WriteAsync(Packets.Pong(early), t.Token).ConfigureAwait(false);
            }

            return;
        }

        await client.WriteAsync(await StatusFrameAsync(hs, server, ct).ConfigureAwait(false), t.Token).ConfigureAwait(false);
        var ping = await Wire.ReadFrameAsync(client, Wire.MaxClientPacket, t.Token).ConfigureAwait(false);
        if (ping is not null && Packets.TryParsePing(ping, out var payload) == ParseResult.Ok)
        {
            await client.WriteAsync(Packets.Pong(payload), t.Token).ConfigureAwait(false);
        }
    }

    // always our MOTD + icon; online the rest (players, version, mod fields) is the real server's
    private async Task<byte[]> StatusFrameAsync(Handshake hs, ServerInstance server, CancellationToken ct)
    {
        if (server.State == ServerState.Online)
        {
            var real = await server.Status.GetAsync(ct).ConfigureAwait(false);
            var icon = icons.Get(server.Config.Look.With(worldOwn), IconState.Online);
            if (real is not null && Packets.StatusResponseFrom(real, MotdVariables.Fill(server.Config.Motd.With(worldOwn).Online, values), icon) is { } frame)
            {
                return frame;
            }

            _ = server.RefreshAsync(CancellationToken.None);
        }

        var waking = server.State is ServerState.Waking or ServerState.Starting;
        var m = server.Config.Motd.With(worldOwn);
        var look = server.Config.Look.With(worldOwn);

        // forced off beats maintenance, like at login; a forced start still booting is just waking
        var forcedOff = server.State == ServerState.Asleep && !server.ForcedStartRunning() ? server.ForcedOffUntil() : null;
        var suspended = waking ? null : forcedOff ?? SuspendedUntil(server);
        var retry = waking || suspended is not null || server.Failures == 0 ? TimeSpan.Zero : server.CooldownRemaining;
        var text = server.Restoring ? Kicker.RestoringText : retry > TimeSpan.Zero ? Kicker.StartFailedJson(retry) : suspended is null ? look.MotdFor(waking ? IconState.Waking : IconState.Asleep, m.Online, m.Sleeping, m.Starting) : forcedOff is not null ? m.ForcedOff : m.Suspended;
        var motd = MotdVariables.Fill(text, values, suspended);

        var v = server.Version;
        var name = string.IsNullOrEmpty(v?.Name) ? FallbackVersionName : v.Name;
        return Packets.StatusResponse(motd, server.MaxPlayers, 0, icons.Get(look, waking ? IconState.Waking : IconState.Asleep), name, v?.Protocol ?? hs.ProtocolVersion);
    }
}
