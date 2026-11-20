using System.Net;

namespace McWod.Host.Net;

/// <summary>
/// Is a client on the LAN (skips hostname filter, later: transfer target).
/// </summary>
public sealed class LocalNetworks
{
    private readonly IPNetwork[] _nets;

    /// <summary>
    /// Initializes a new instance of the <see cref="LocalNetworks"/> class. Takes the CIDR ranges that count as the local network.
    /// </summary>
    /// <param name="cidrs">The validated CIDR ranges; when empty, any private, loopback or link-local IP address counts as local.</param>
    public LocalNetworks(IEnumerable<string> cidrs) => _nets = cidrs.Select(c => IPNetwork.Parse(c)).ToArray();

    /// <summary>
    /// Returns whether the address lies in one of the local networks and so counts as a LAN client.
    /// </summary>
    /// <param name="ip">The IP address of the client.</param>
    /// <returns>
    /// True when the address is local; otherwise, false.
    /// </returns>
    public bool Contains(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        if (_nets.Length > 0)
        {
            return _nets.Any(n => n.Contains(ip));
        }

        if (IPAddress.IsLoopback(ip) || ip.IsIPv6LinkLocal || ip.IsIPv6UniqueLocal)
        {
            return true;
        }

        var b = ip.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || (b[0] == 172 && (b[1] & 0xF0) == 16) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254));
    }
}
