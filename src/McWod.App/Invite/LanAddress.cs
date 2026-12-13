using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace McWod.App.Invite;

/// <summary>
/// Finds the IPv4 address of this device in the home network.
/// </summary>
public static class LanAddress
{
    private static readonly string[] Virtual = ["docker", "br-", "veth", "virbr", "tun", "tap", "wg", "tailscale", "zt", "vboxnet", "vmnet", "utun"];

    /// <summary>
    /// Returns the address of the interface that has the default route, without Docker, VPN and loopback, or null if there is none.
    /// </summary>
    /// <returns>
    /// The IPv4 address as text, or null when none is found.
    /// </returns>
    public static string? Find() => FindAll().FirstOrDefault();

    /// <summary>
    /// Returns every such address, one per interface, by the same rule as <see cref="Find"/>.
    /// </summary>
    /// <returns>
    /// The IPv4 addresses as text, or an empty array when none is found.
    /// </returns>
    public static string[] FindAll() =>
        PickAll(NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up).Select(n =>
            (n.Name, n.NetworkInterfaceType, n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)),
                n.GetIPProperties().UnicastAddresses.Select(a => a.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork))));

    /// <summary>
    /// Picks the address from the given interfaces without touching the machine.
    /// </summary>
    /// <param name="nics">The network interfaces as name, type, whether it has an IPv4 gateway, and its first IPv4 address.</param>
    /// <returns>
    /// The IPv4 address as text, or null when no interface fits.
    /// </returns>
    internal static string? Pick(IEnumerable<(string Name, NetworkInterfaceType Type, bool Gateway, IPAddress? Ip)> nics) => PickAll(nics).FirstOrDefault();

    /// <summary>
    /// Picks all addresses from the given interfaces without touching the machine.
    /// </summary>
    /// <param name="nics">The network interfaces as name, type, whether it has an IPv4 gateway, and its first IPv4 address.</param>
    /// <returns>
    /// The IPv4 addresses as text.
    /// </returns>
    internal static string[] PickAll(IEnumerable<(string Name, NetworkInterfaceType Type, bool Gateway, IPAddress? Ip)> nics) =>
        nics.Where(n => n.Gateway && n.Ip is not null && n.Type is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp)
                && !Virtual.Any(v => n.Name.StartsWith(v, StringComparison.OrdinalIgnoreCase)) && !IPAddress.IsLoopback(n.Ip) && !n.Ip.ToString().StartsWith("169.254.", StringComparison.Ordinal))
            .Select(n => n.Ip!.ToString()).ToArray();
}
