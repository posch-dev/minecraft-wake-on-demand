using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Minecraft.Server;

/// <summary>
/// Status ping against a running MC server.
/// </summary>
public static class StatusProbe
{
    // json string max 32767 chars, favicon included
    private const int MaxResponse = 1 << 20;

    /// <summary>
    /// Handshake + status request, reads the answer.
    /// </summary>
    /// <param name="host">The IP address of the server.</param>
    /// <param name="port">The Minecraft port of the server.</param>
    /// <param name="timeout">The time limit for the whole exchange.</param>
    /// <param name="proxyProtocol">Whether to send a PROXY LOCAL header first.</param>
    /// <param name="ct">The token to cancel the operation; cancellation throws.</param>
    /// <returns>
    /// The server version (empty when unreadable), or null when there is no valid answer.
    /// </returns>
    public static async Task<ServerVersion?> PingAsync(string host, int port, TimeSpan timeout, bool proxyProtocol = false, CancellationToken ct = default) =>
        await FetchJsonAsync(host, port, timeout, proxyProtocol, ct).ConfigureAwait(false) is { } json ? ParseVersion(json) : null;

    /// <summary>
    /// Runs the same exchange as the status query but returns the raw status JSON, or null when the server does not answer.
    /// </summary>
    /// <param name="host">The IP address of the server.</param>
    /// <param name="port">The Minecraft port of the server.</param>
    /// <param name="timeout">The time limit for the whole exchange.</param>
    /// <param name="proxyProtocol">Whether to send a PROXY LOCAL header first, which the server needs on every connection.</param>
    /// <param name="ct">The token to cancel the operation; cancellation throws.</param>
    /// <returns>
    /// The status JSON text as sent, or null when there is no valid answer.
    /// </returns>
    public static async Task<string?> FetchJsonAsync(string host, int port, TimeSpan timeout, bool proxyProtocol = false, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        using var tcp = new TcpClient();
        try
        {
            await tcp.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
            var s = tcp.GetStream();
            if (proxyProtocol)
            {
                await s.WriteAsync(ProxyProtocol.Local(), cts.Token).ConfigureAwait(false);
            }

            await s.WriteAsync(Handshake.Build(-1, host, (ushort)port, 1), cts.Token).ConfigureAwait(false); // -1 = any version (wiki), kept
            await s.WriteAsync(Packets.StatusRequest(), cts.Token).ConfigureAwait(false);
            var frame = await Wire.ReadFrameAsync(s, MaxResponse, cts.Token).ConfigureAwait(false);
            return frame is null ? null : ReadJson(frame);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null; // timeout, container still booting
        }
        catch (Exception e) when (e is SocketException or IOException or InvalidDataException)
        {
            return null;
        }
    }

    private static string? ReadJson(byte[] frame)
    {
        if (Packets.TryReadId(frame, out var id, out var off) != ParseResult.Ok || id != PacketIds.Handshake)
        {
            return null;
        }

        var body = frame.AsSpan(off);
        if (VarInt.TryRead(body, out var len, out var n) != ParseResult.Ok || len < 0 || len > body.Length - n)
        {
            return null;
        }

        return Encoding.UTF8.GetString(body.Slice(n, len));
    }

    private static ServerVersion ParseVersion(string json)
    {
        try
        {
            var p = JsonSerializer.Deserialize(json, StatusJsonContext.Default.StatusPayload);
            return new ServerVersion(p?.Version.Name ?? string.Empty, p?.Version.Protocol ?? 0);
        }
        catch (JsonException)
        {
            return new ServerVersion(string.Empty, 0); // answered, version unknown
        }
    }
}
