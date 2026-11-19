using System.Net;
using System.Net.Sockets;

namespace McWod.Core.Net;

/// <summary>
/// Builds and sends wake-on-LAN magic packets that power on a sleeping PC.
/// </summary>
public static class WakeOnLan
{
    /// <summary>
    /// Port 9 (discard), where WoL hardware listens.
    /// </summary>
    public const int DefaultPort = 9;

    /// <summary>
    /// Builds the magic packet: six bytes of 0xFF followed by the MAC address 16 times, 102 bytes in total.
    /// </summary>
    /// <param name="mac">The MAC address in the form AA:BB:CC:DD:EE:FF, separated by ':' or '-'.</param>
    /// <returns>
    /// The magic packet as bytes.
    /// </returns>
    public static byte[] BuildPacket(string mac)
    {
        var hex = mac.Replace(":", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        if (hex.Length != 12)
        {
            throw new ArgumentException($"MAC \"{mac}\" needs 6 hex pairs", nameof(mac));
        }

        var bytes = Convert.FromHexString(hex);
        var packet = new byte[102];
        Array.Fill(packet, (byte)0xFF, 0, 6);
        for (var i = 0; i < 16; i++)
        {
            bytes.CopyTo(packet, 6 + (i * 6));
        }

        return packet;
    }

    /// <summary>
    /// Sends one magic packet to the target address over UDP.
    /// </summary>
    /// <param name="mac">The MAC address of the machine to wake.</param>
    /// <param name="target">The broadcast address in broadcast mode, or the server IP in unicast mode.</param>
    /// <param name="broadcast">True to set SO_BROADCAST on the socket.</param>
    /// <param name="port">The UDP port; tests use their own.</param>
    /// <param name="ct">The token that cancels sending.</param>
    /// <returns>
    /// A task that completes when the packet is sent.
    /// </returns>
    public static async Task SendAsync(string mac, string target, bool broadcast, int port = DefaultPort, CancellationToken ct = default)
    {
        var packet = BuildPacket(mac);
        var address = IPAddress.Parse(target);
        using var udp = new UdpClient(address.AddressFamily) { EnableBroadcast = broadcast };
        await udp.SendAsync(packet, new IPEndPoint(address, port), ct).ConfigureAwait(false);
    }
}
