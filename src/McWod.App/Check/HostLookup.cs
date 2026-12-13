using McWod.Host.Net;

namespace McWod.App.Check;

/// <summary>
/// Finds the server PC in the network for setup, by scanning local networks or reading the MAC of one PC.
/// </summary>
public static class HostLookup
{
    /// <summary>
    /// Gets the text that is shown when no MAC was found.
    /// </summary>
    public const string MacNotFound = ArpTable.NotFound;

    /// <summary>
    /// Scans every local network for hosts and returns the hits together with a message, reporting progress on the way.
    /// </summary>
    /// <param name="progress">The callback that receives progress text.</param>
    /// <param name="ct">The token that stops the scan.</param>
    /// <returns>
    /// A task with the devices found and a result text.
    /// </returns>
    public static Task<(List<ScanHit> Hits, string Message)> ScanAsync(Action<string> progress, CancellationToken ct) => LanScan.FindAsync(progress, ct);

    /// <summary>
    /// Reads the MAC of a PC that is switched on, or returns null if it cannot be read.
    /// </summary>
    /// <param name="ip">The IPv4 address.</param>
    /// <returns>
    /// A task with the MAC address, or null when it is not found.
    /// </returns>
    public static Task<string?> DetectMacAsync(string ip) => ArpTable.DetectAsync(ip);
}
