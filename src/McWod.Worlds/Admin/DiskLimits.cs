using McWod.Core.Config;
using McWod.Core.Dashboard;

namespace McWod.Worlds.Admin;

/// <summary>
/// Checks the disk lines of the server stats against the configured limits. A disk counts as low only below both limits, the smaller one wins, and a limit of 0 switches it off.
/// </summary>
public static class DiskLimits
{
    /// <summary>
    /// Returns a text about the first disk that is under its limit, or null when all are fine. The data disk is checked before the backup disk.
    /// </summary>
    /// <param name="s">The server stats with the disk lines.</param>
    /// <param name="c">The configured disk limits.</param>
    /// <returns>
    /// A text such as "data 3G free of 500G", or null when all disks are fine or unknown.
    /// </returns>
    public static string? Low(ServerStats s, DiskConfig c) =>
        Under("data", s.DiskFreeBytes, s.DiskTotalBytes, c) ?? Under("backup", s.BackupFreeBytes, s.BackupTotalBytes, c);

    private static string? Under(string what, long? free, long? total, DiskConfig c)
    {
        if (free is not { } f || total is not { } t)
        {
            return null;
        }

        var limits = new[] { t * c.MinPercent / 100, (long)c.MinGb << 30 }.Where(x => x > 0).ToArray();
        return limits.Length > 0 && f < limits.Min() ? $"{what} {Fmt.Bytes(f)} free of {Fmt.Bytes(t)}" : null;
    }
}
