namespace McWod.Host.Net;

/// <summary>
/// Reads MACs from the kernel ARP cache (/proc/net/arp).
/// </summary>
public static class ArpTable
{
    /// <summary>
    /// Text when <see cref="DetectAsync"/> finds nothing.
    /// </summary>
    public const string NotFound = "MAC not found. Is the PC on? You can also type it in.";

    private const string ProcPath = "/proc/net/arp";

    /// <summary>
    /// MAC for an IP, only if the host answered recently (ping/connect it first).
    /// </summary>
    /// <param name="ip">The IPv4 address of the host as text.</param>
    /// <param name="path">The path of the ARP table file; tests use their own.</param>
    /// <returns>
    /// The MAC address in the form AA:BB:CC:DD:EE:FF, or null when it is unknown or the file cannot be read.
    /// </returns>
    public static string? Lookup(string ip, string path = ProcPath)
    {
        try
        {
            return Parse(File.ReadAllText(path), ip);
        }
        catch (IOException)
        {
            return null; // not linux
        }
    }

    /// <summary>
    /// Pings once to fill the cache, then Lookup.
    /// </summary>
    /// <param name="ip">The IPv4 address of the host as text.</param>
    /// <returns>
    /// A task with the MAC address in the form AA:BB:CC:DD:EE:FF, or null when it is unknown.
    /// </returns>
    public static async Task<string?> DetectAsync(string ip)
    {
        try
        {
            using var ping = new System.Net.NetworkInformation.Ping();
            await ping.SendPingAsync(ip, 2000).ConfigureAwait(false);
        }
        catch (Exception e) when (e is System.Net.NetworkInformation.PingException or ArgumentException or System.Net.Sockets.SocketException)
        {
            // no answer, cache may still know it
        }

        return Lookup(ip);
    }

    /// <summary>
    /// Looks up the MAC address of an IP in the text of the ARP table. Returns null when the IP is not listed.
    /// </summary>
    /// <param name="text">The content of the ARP table file.</param>
    /// <param name="ip">The IPv4 address to look up, as text.</param>
    /// <returns>
    /// The MAC address in uppercase, or null when the IP address is not listed with one.
    /// </returns>
    public static string? Parse(string text, string ip)
    {
        foreach (var line in text.Split('\n'))
        {
            // IP address, HW type, Flags, HW address, Mask, Device
            var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length >= 4 && f[0] == ip && f[3].Length == 17 && f[3] != "00:00:00:00:00:00")
            {
                return f[3].ToUpperInvariant();
            }
        }

        return null;
    }
}
