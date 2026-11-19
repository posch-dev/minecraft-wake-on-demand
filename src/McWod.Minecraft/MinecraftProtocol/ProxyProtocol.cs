using System.Net;
using System.Net.Sockets;

namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// HAProxy PROXY protocol v2 header, sent before the first Minecraft byte.
/// </summary>
public static class ProxyProtocol
{
    private static readonly byte[] Signature = [0x0D, 0x0A, 0x0D, 0x0A, 0x00, 0x0D, 0x0A, 0x51, 0x55, 0x49, 0x54, 0x0A];

    /// <summary>
    /// Builds the PROXY protocol header that passes the real client address on to the server.
    /// </summary>
    /// <param name="client">The real address of the client.</param>
    /// <param name="local">The address the client connected to.</param>
    /// <returns>
    /// The PROXY header bytes; a LOCAL header without addresses when either endpoint is null or not an IP endpoint.
    /// </returns>
    public static byte[] Header(EndPoint? client, EndPoint? local)
    {
        if (client is not IPEndPoint c || local is not IPEndPoint l)
        {
            return Local();
        }

        // one family for both: v4 unless either is real v6
        var v6 = !(c.Address.IsIPv4MappedToIPv6 || c.Address.AddressFamily == AddressFamily.InterNetwork)
            || !(l.Address.IsIPv4MappedToIPv6 || l.Address.AddressFamily == AddressFamily.InterNetwork);
        var size = v6 ? 16 : 4;
        var h = new byte[16 + (2 * size) + 4];
        Signature.CopyTo(h, 0);
        h[12] = 0x21; // v2, PROXY
        h[13] = (byte)(v6 ? 0x21 : 0x11); // TCP over IPv6 / IPv4
        h[14] = 0;
        h[15] = (byte)((2 * size) + 4);
        Put(h, 16, c.Address, v6);
        Put(h, 16 + size, l.Address, v6);
        h[16 + (2 * size)] = (byte)(c.Port >> 8);
        h[17 + (2 * size)] = (byte)c.Port;
        h[18 + (2 * size)] = (byte)(l.Port >> 8);
        h[19 + (2 * size)] = (byte)l.Port;
        return h;
    }

    /// <summary>
    /// LOCAL header: McWOD's own connection (status ping), no client behind it.
    /// </summary>
    /// <returns>
    /// The PROXY LOCAL header bytes.
    /// </returns>
    public static byte[] Local()
    {
        var h = new byte[16];
        Signature.CopyTo(h, 0);
        h[12] = 0x20;
        return h;
    }

    private static void Put(byte[] h, int at, IPAddress a, bool v6) =>
        (v6 ? a.MapToIPv6() : a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a).TryWriteBytes(h.AsSpan(at), out _);
}
