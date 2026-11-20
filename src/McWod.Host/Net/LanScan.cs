namespace McWod.Host.Net;

/// <summary>
/// Scan of every local network, used by the web setup.
/// </summary>
public static class LanScan
{
    /// <summary>
    /// Scans all local networks, hits once per IP.
    /// </summary>
    /// <param name="progress">The callback that receives progress lines such as "Scanning 192.168.1.0/24... 12/253".</param>
    /// <param name="ct">A token to cancel the scan.</param>
    /// <returns>
    /// A task with the devices found and the message to show when the scan is done.
    /// </returns>
    public static async Task<(List<ScanHit> Hits, string Message)> FindAsync(Action<string> progress, CancellationToken ct)
    {
        var nets = NetworkScanner.LocalNetworks();
        var all = new List<ScanHit>();
        foreach (var (cidr, hosts) in nets)
        {
            var net = cidr;
            all.AddRange(await NetworkScanner.ScanAsync(hosts, (d, t) => progress($"Scanning {net}... {d}/{t}"), ct).ConfigureAwait(false));
        }

        var hits = all.DistinctBy(h => h.Ip).ToList();
        return (hits, Message(nets.Count, hits.Count));
    }

    /// <summary>
    /// Builds the summary line shown once a LAN scan has finished.
    /// </summary>
    /// <param name="networks">The number of networks scanned.</param>
    /// <param name="found">The number of devices found.</param>
    /// <returns>
    /// The summary line for the scan result.
    /// </returns>
    public static string Message(int networks, int found) =>
        networks == 0 ? "No active network found" : found == 0 ? "No devices found" : $"Found {found} devices, pick one";
}
