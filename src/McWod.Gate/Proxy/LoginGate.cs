using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using McWod.Core;
using McWod.Core.Events;
using McWod.Minecraft.MinecraftProtocol;
using McWod.Power.Server;
using Microsoft.Extensions.Logging;

namespace McWod.Gate.Proxy;

/// <summary>
/// Handles the login path while nothing is forwarded.
/// </summary>
/// <remarks>
/// It covers the name check, Mojang verify, wake lists, refusal reasons and the wake itself.
/// </remarks>
/// <param name="kicker">Sends the disconnect with a refusal reason.</param>
/// <param name="events">Sink for wake denial events and listener check.</param>
/// <param name="log">Logger for wake and refusal lines.</param>
internal sealed partial class LoginGate(Kicker kicker, ProxyEvents events, ILogger log)
{
    private static readonly Lazy<RSA> Rsa = new(() => RSA.Create(1024));

    /// <summary>
    /// Gets or sets the async provider for whether the server runs online-mode. If so, waking needs a Mojang-verified name.
    /// </summary>
    internal Func<CancellationToken, Task<bool>> OnlineMode { get; set; } = static _ => Task.FromResult(false);

    /// <summary>
    /// Gets or sets the Mojang session server client used to verify names of online-mode logins.
    /// </summary>
    internal MojangSession Session { get; set; } = new(new HttpClient { Timeout = ProxyIo.IoTimeout });

    /// <summary>
    /// Reads the name, checks Mojang, lists and refusal reasons, then wakes the server and kicks.
    /// </summary>
    /// <param name="client">Client stream right after the handshake.</param>
    /// <param name="hs">The client's handshake, its protocol version selects the login packet layout.</param>
    /// <param name="ep">Client address, null if unknown.</param>
    /// <param name="remote">Client text for the log.</param>
    /// <param name="server">The routed server that may get woken.</param>
    /// <param name="ct">Shutdown token.</param>
    /// <returns>
    /// A task that completes when the client is kicked or gone.
    /// </returns>
    internal async Task WakeAsync(NetworkStream client, Handshake hs, IPEndPoint? ep, string remote, ServerInstance server, CancellationToken ct)
    {
        var restricted = server.Config.WakeList.Count > 0 || server.Config.WakeBlacklist.Count > 0;
        var verify = await OnlineMode(ct).ConfigureAwait(false);
        string? who = null;
        if (restricted || verify || events.Listening)
        {
            who = await ReadNameAsync(client, hs.ProtocolVersion, ct).ConfigureAwait(false);
            if (who is null && (restricted || verify))
            {
                await kicker.KickAsync(client, server.Config.Motd.WakeDenied, ct).ConfigureAwait(false);
                return;
            }
        }

        // same as a vanilla online-mode server: only a real account wakes it, later kicks go out encrypted
        SecureStream? secure = null;
        if (verify)
        {
            (secure, who) = await VerifyAsync(client, hs.ProtocolVersion, who!, remote, ct).ConfigureAwait(false);
            if (secure is null)
            {
                return;
            }

            client = secure;
        }

        using var keep = secure;

        if (await RefuseWakeAsync(client, remote, ep, who, server, ct).ConfigureAwait(false))
        {
            return;
        }

        if (restricted && !await MayWakeAsync(client, remote, server, who!, ep?.Address, ct).ConfigureAwait(false))
        {
            return;
        }

        if (server.State is not (ServerState.Waking or ServerState.Starting) && server.Failures > 0 && server.CooldownRemaining is { } left && left > TimeSpan.Zero)
        {
            await kicker.KickAsync(client, Kicker.StartFailedJson(left), ct).ConfigureAwait(false);
            return;
        }

        // wake runs on, player reconnects once it's up; state Online but no answer -> wake pings + fixes it
        LogWaking(log, remote, server.Name);
        _ = server.WakeAsync(who, CancellationToken.None);
        await kicker.KickAsync(client, server.Config.Motd.LoginWait, ct).ConfigureAwait(false);
    }

    // name from Login Start, null = garbage or nothing sent in time
    private static async Task<string?> ReadNameAsync(NetworkStream client, int protocol, CancellationToken ct)
    {
        using var t = ProxyIo.Timeout(ct);
        var frame = await Wire.ReadFrameAsync(client, Wire.MaxClientPacket, t.Token).ConfigureAwait(false);
        return frame is not null && Packets.TryParseLoginStart(frame, protocol, out var name, out _) == ParseResult.Ok ? ProxyIo.Clean(name) : null;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "login from {Remote}, waking {Server}")]
    private static partial void LogWaking(ILogger logger, string remote, string server);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Remote}: \"{Name}\" is not on the wake list, not waking")]
    private static partial void LogWakeDenied(ILogger logger, string remote, string name);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Remote}: \"{Name}\" is on the wake blacklist, not waking")]
    private static partial void LogBlacklisted(ILogger logger, string remote, string name);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Remote}: \"{Name}\" is not verified by Mojang, not waking")]
    private static partial void LogUnverified(ILogger logger, string remote, string name);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Remote}: session server failed ({Error}), not waking")]
    private static partial void LogSessionDown(ILogger logger, string remote, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Remote}: forced off until {Until}, not waking")]
    private static partial void LogForcedOff(ILogger logger, string remote, string until);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Remote}: wake suspended, not waking")]
    private static partial void LogSuspended(ILogger logger, string remote);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Remote}: restore running, not waking")]
    private static partial void LogRestoring(ILogger logger, string remote);

    private async Task<bool> RefuseWakeAsync(NetworkStream client, string remote, IPEndPoint? ep, string? who, ServerInstance server, CancellationToken ct)
    {
        if (server.Uninstalling)
        {
            await kicker.KickAsync(client, Kicker.UninstallingText, ct).ConfigureAwait(false);
            return true;
        }

        if (server.Restoring)
        {
            LogRestoring(log, remote);
            await kicker.KickAsync(client, Kicker.RestoringText, ct).ConfigureAwait(false);
            return true;
        }

        if (server.NoWorld)
        {
            await kicker.KickAsync(client, Kicker.NoWorldText, ct).ConfigureAwait(false);
            return true;
        }

        if (server.ForcedOffUntil() is { } until)
        {
            // forced start still booting: same text as any wake, no new wake
            if (server.ForcedStartRunning() && server.State is ServerState.Waking or ServerState.Starting)
            {
                await kicker.KickAsync(client, server.Config.Motd.LoginWait, ct).ConfigureAwait(false);
                return true;
            }

            LogForcedOff(log, remote, until);
            events.Emit("wake_denied_schedule", ep?.Address, who, until);
            await kicker.KickAsync(client, server.Config.Motd.ForcedOff, ct, until).ConfigureAwait(false);
            return true;
        }

        // suspended (maintenance): joins don't wake; a wake already running just goes on
        if (StatusResponder.SuspendedUntil(server) is { } end)
        {
            LogSuspended(log, remote);
            await kicker.KickAsync(client, server.Config.Motd.Suspended, ct, end).ConfigureAwait(false);
            return true;
        }

        return false;
    }

    // encryption handshake + hasJoined; null stream = refused, kicked or closed already
    private async Task<(SecureStream? Stream, string? Name)> VerifyAsync(NetworkStream client, int protocol, string name, string remote, CancellationToken ct)
    {
        var key = Rsa.Value.ExportSubjectPublicKeyInfo();
        var token = RandomNumberGenerator.GetBytes(4);
        byte[]? frame;
        using (var t = ProxyIo.Timeout(ct))
        {
            await client.WriteAsync(LoginEncryption.Request(key, token, protocol), t.Token).ConfigureAwait(false);
            frame = await Wire.ReadFrameAsync(client, Wire.MaxClientPacket, t.Token).ConfigureAwait(false);
        }

        byte[] secret;
        try
        {
            if (frame is null || !LoginEncryption.TryParseResponse(frame, protocol, out var encSecret, out var encToken))
            {
                return (null, null);
            }

            secret = Rsa.Value.Decrypt(encSecret, RSAEncryptionPadding.Pkcs1);
            if (secret.Length != 16 || (encToken is not null && !Rsa.Value.Decrypt(encToken, RSAEncryptionPadding.Pkcs1).AsSpan().SequenceEqual(token)))
            {
                return (null, null);
            }
        }
        catch (CryptographicException)
        {
            return (null, null);
        }

        var secure = new SecureStream(client.Socket, secret);
        try
        {
            var hash = LoginEncryption.ServerHash(secret, key);
            var verified = await Session.HasJoinedAsync(name, hash, ct).ConfigureAwait(false);
            if (verified is not null)
            {
                return (secure, ProxyIo.Clean(verified));
            }

            LogUnverified(log, remote, name);
            await kicker.KickAsync(secure, Kicker.UnverifiedText, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            LogSessionDown(log, remote, e.Message);
            await kicker.KickAsync(secure, Kicker.SessionDownText, ct).ConfigureAwait(false);
        }

        secure.Dispose();
        return (null, null);
    }

    // wake_blacklist first, then wake_list: false = denied (kicked)
    private async Task<bool> MayWakeAsync(NetworkStream client, string remote, ServerInstance server, string name, IPAddress? ip, CancellationToken ct)
    {
        // MC names are unique case-insensitively
        var blacklisted = server.Config.WakeBlacklist.Contains(name, StringComparer.OrdinalIgnoreCase);
        var list = server.Config.WakeList;
        if (!blacklisted && (list.Count == 0 || list.Contains(name, StringComparer.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (blacklisted)
        {
            LogBlacklisted(log, remote, name);
        }
        else
        {
            LogWakeDenied(log, remote, name);
        }

        events.Emit("wake_denied_list", ip, name, reason: blacklisted ? WebhookEvent.BlacklistReason : WebhookEvent.NotListedReason);
        await kicker.KickAsync(client, server.Config.Motd.WakeDenied, ct).ConfigureAwait(false);
        return false;
    }
}
