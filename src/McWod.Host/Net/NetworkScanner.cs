using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace McWod.Host.Net;

/// <summary>
/// Finds LAN devices: ping sweep, then read the ARP cache.
/// </summary>
public static class NetworkScanner
{
    /// <summary>
    /// Hosts of a subnet without own, network, broadcast and gateway address, anything bigger than /24 shrinks to the /24 around own.
    /// </summary>
    /// <param name="own">The IPv4 address of this machine on that interface.</param>
    /// <param name="prefix">The prefix length of the subnet.</param>
    /// <param name="gateway">The default route on that interface, which is never the server PC and is therefore left out.</param>
    /// <returns>
    /// The addresses to probe, which are none for a /31 or /32 prefix.
    /// </returns>
    public static IReadOnlyList<IPAddress> Hosts(IPAddress own, int prefix, IPAddress? gateway = null)
    {
        prefix = Math.Max(prefix, 24);
        if (prefix > 30)
        {
            return [];
        }

        var (addr, mask) = Bits(own, prefix);
        var net = addr & mask;
        var hosts = new List<IPAddress>();
        for (var a = net + 1; a < (net | ~mask); a++)
        {
            var ip = new IPAddress([(byte)(a >> 24), (byte)(a >> 16), (byte)(a >> 8), (byte)a]);
            if (a != addr && !ip.Equals(gateway))
            {
                hosts.Add(ip);
            }
        }

        return hosts;
    }

    /// <summary>
    /// "192.168.1.0/24" for the network text in the progress line.
    /// </summary>
    /// <param name="own">The IPv4 address of this machine.</param>
    /// <param name="prefix">The prefix length of the subnet, raised to at least 24 as in Hosts.</param>
    /// <returns>
    /// The network in CIDR form.
    /// </returns>
    public static string Cidr(IPAddress own, int prefix)
    {
        prefix = Math.Max(prefix, 24);
        var (addr, mask) = Bits(own, prefix);
        var net = addr & mask;
        return $"{net >> 24}.{(net >> 16) & 255}.{(net >> 8) & 255}.{net & 255}/{prefix}";
    }

    /// <summary>
    /// Networks of this machine (up, non-loopback IPv4).
    /// </summary>
    /// <returns>
    /// One entry per network with its CIDR text and the hosts to probe.
    /// </returns>
    public static IReadOnlyList<(string Cidr, IReadOnlyList<IPAddress> Hosts)> LocalNetworks()
    {
        var nets = new List<(string, IReadOnlyList<IPAddress>)>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            var props = nic.GetIPProperties();
            var gw = props.GatewayAddresses.Select(g => g.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
            foreach (var u in props.UnicastAddresses)
            {
                var hosts = u.Address.AddressFamily == AddressFamily.InterNetwork ? Hosts(u.Address, u.PrefixLength, gw) : [];
                if (hosts.Count > 0)
                {
                    nets.Add((Cidr(u.Address, u.PrefixLength), hosts));
                }
            }
        }

        return nets;
    }

    /// <summary>
    /// Real scan: ping, ARP cache, reverse DNS.
    /// </summary>
    /// <param name="hosts">The addresses to probe.</param>
    /// <param name="progress">The callback that receives the number of hosts done and the total, possibly from any thread.</param>
    /// <param name="ct">A token to cancel the scan.</param>
    /// <returns>
    /// A task with the devices that have a known MAC address, sorted by IP address.
    /// </returns>
    public static Task<IReadOnlyList<ScanHit>> ScanAsync(IReadOnlyList<IPAddress> hosts, Action<int, int>? progress, CancellationToken ct) =>
        ScanAsync(hosts, Ping, ip => ArpTable.Lookup(ip), ReverseDns, progress, ct);

    /// <summary>
    /// Scans the networks for devices. The lookups are passed in so tests can use fakes.
    /// </summary>
    /// <param name="hosts">The addresses to probe.</param>
    /// <param name="probe">The action that touches a host, such as a ping; its answer does not matter because the ARP cache fills anyway.</param>
    /// <param name="macOf">The ARP lookup that returns the MAC address of an IP address, or null when it is unknown.</param>
    /// <param name="nameOf">The reverse DNS lookup, which returns null when the address has no name.</param>
    /// <param name="progress">The callback that receives the number of hosts done and the total, possibly from any thread.</param>
    /// <param name="ct">A token to cancel the scan.</param>
    /// <returns>
    /// A task with the devices that have a known MAC address, sorted by IP address.
    /// </returns>
    public static async Task<IReadOnlyList<ScanHit>> ScanAsync(
        IReadOnlyList<IPAddress> hosts,
        Func<IPAddress, CancellationToken, Task> probe,
        Func<string, string?> macOf,
        Func<IPAddress, CancellationToken, Task<string?>> nameOf,
        Action<int, int>? progress,
        CancellationToken ct)
    {
        var done = 0;
        var hits = new System.Collections.Concurrent.ConcurrentBag<ScanHit>();
        var opts = new ParallelOptions { MaxDegreeOfParallelism = 64, CancellationToken = ct };
        await Parallel.ForEachAsync(hosts, opts, async (ip, token) =>
        {
            await probe(ip, token).ConfigureAwait(false);
            if (macOf(ip.ToString()) is { } mac)
            {
                hits.Add(new ScanHit(await nameOf(ip, token).ConfigureAwait(false) ?? string.Empty, ip.ToString(), mac));
            }

            progress?.Invoke(Interlocked.Increment(ref done), hosts.Count);
        }).ConfigureAwait(false);
        return hits.OrderBy(h => IPAddress.Parse(h.Ip).GetAddressBytes(), Comparer<byte[]>.Create(Compare)).ToList();
    }

    /// <summary>
    /// Scan list text: name column as wide as the longest name (max 25), longer names cut to 22 + "...".
    /// </summary>
    /// <param name="hits">The devices found by the scan.</param>
    /// <returns>
    /// The header line and one row per device.
    /// </returns>
    public static (string Header, IReadOnlyList<string> Rows) Table(IReadOnlyList<ScanHit> hits)
    {
        static string Short(string n) => n.Length > 25 ? n[..22] + "..." : n;
        var w = Math.Max(4, hits.Select(h => Short(h.Name).Length).DefaultIfEmpty(0).Max());
        return ($"{"Name".PadRight(w)}  {"IP",-15}  MAC", hits.Select(h => $"{Short(h.Name).PadRight(w)}  {h.Ip,-15}  {h.Mac}").ToList());
    }

    private static (uint Addr, uint Mask) Bits(IPAddress own, int prefix)
    {
        var o = own.GetAddressBytes();
        return ((uint)((o[0] << 24) | (o[1] << 16) | (o[2] << 8) | o[3]), uint.MaxValue << (32 - prefix));
    }

    private static int Compare(byte[] a, byte[] b) => a.AsSpan().SequenceCompareTo(b);

    private static async Task Ping(IPAddress ip, CancellationToken ct)
    {
        try
        {
            using var ping = new Ping();
            await ping.SendPingAsync(ip, 500).WaitAsync(ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is PingException or SocketException or InvalidOperationException)
        {
            // no answer, ARP may still know it
        }
    }

    private static async Task<string?> ReverseDns(IPAddress ip, CancellationToken ct)
    {
        try
        {
            var name = (await Dns.GetHostEntryAsync(ip).WaitAsync(TimeSpan.FromSeconds(1), ct).ConfigureAwait(false)).HostName;
            return name == ip.ToString() ? null : name; // no PTR = the IP again, show nothing
        }
        catch (Exception e) when (e is SocketException or TimeoutException)
        {
            return null;
        }
    }
}
