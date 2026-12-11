using System.Globalization;
using System.Text.RegularExpressions;

namespace McWod.Worlds.Admin;

/// <summary>
/// Holds the load of the Minecraft server. A value is null when it is not known, because the server sleeps, the backend cannot tell or vanilla has no tps.
/// </summary>
public sealed partial class ServerStats
{
    /// <summary>
    /// Gets or sets the processor load of the container in percent, where 100 is one core.
    /// </summary>
    public double? CpuPercent { get; set; }

    /// <summary>
    /// Gets or sets how many bytes of memory the server container uses.
    /// </summary>
    public long? MemUsedBytes { get; set; }

    /// <summary>
    /// Gets or sets the memory limit of the server container in bytes.
    /// </summary>
    public long? MemLimitBytes { get; set; }

    /// <summary>
    /// Gets or sets how many bytes the data folder takes.
    /// </summary>
    public long? DiskUsedBytes { get; set; }

    /// <summary>
    /// Gets or sets how many bytes are free on the disk of the data folder.
    /// </summary>
    public long? DiskFreeBytes { get; set; }

    /// <summary>
    /// Gets or sets the size in bytes of the disk of the data folder.
    /// </summary>
    public long? DiskTotalBytes { get; set; }

    /// <summary>
    /// Gets or sets how many bytes are free on the disk of the automatic backups. Null means there is no compose backup folder.
    /// </summary>
    public long? BackupFreeBytes { get; set; }

    /// <summary>
    /// Gets or sets the size in bytes of the disk of the automatic backups.
    /// </summary>
    public long? BackupTotalBytes { get; set; }

    /// <summary>
    /// Gets or sets the ticks per second of the last minute, which Paper and similar servers report.
    /// </summary>
    public double? Tps { get; set; }

    /// <summary>
    /// Gets or sets the milliseconds per tick as an average of the last 5 seconds, which Paper reports.
    /// </summary>
    public double? Mspt { get; set; }

    /// <summary>
    /// Reads the wrapper's stats output into values, and leaves a value null when its line is missing.
    /// </summary>
    /// <param name="text">The stats output of the wrapper.</param>
    /// <returns>
    /// The parsed stats, without tps and mspt.
    /// </returns>
    internal static ServerStats Parse(string text)
    {
        var s = new ServerStats();
        if (CpuLine().Match(text) is { Success: true } c)
        {
            s.CpuPercent = Num(c.Groups[1].Value);
        }

        if (MemLine().Match(text) is { Success: true } m)
        {
            s.MemUsedBytes = Size(m.Groups[1].Value, m.Groups[2].Value);
            s.MemLimitBytes = m.Groups[3].Success ? Size(m.Groups[3].Value, m.Groups[4].Value) : null;
        }

        if (DiskLine().Match(text) is { Success: true } d)
        {
            s.DiskUsedBytes = KiB(d.Groups[1].Value);
            s.DiskFreeBytes = KiB(d.Groups[2].Value);
            s.DiskTotalBytes = d.Groups[3].Success ? KiB(d.Groups[3].Value) : null;
        }

        if (BackupDiskLine().Match(text) is { Success: true } b)
        {
            s.BackupFreeBytes = KiB(b.Groups[1].Value);
            s.BackupTotalBytes = KiB(b.Groups[2].Value);
        }

        return s;
    }

    /// <summary>
    /// Returns the first number after the colon of a tps or mspt reply, or null when there is none.
    /// </summary>
    /// <param name="reply">The rcon reply, which may contain color codes.</param>
    /// <returns>
    /// The first number of the reply, or null when the server does not know the command.
    /// </returns>
    internal static double? ParseTick(string reply)
    {
        var plain = ColorCode().Replace(reply, string.Empty);
        var i = plain.IndexOf(':', StringComparison.Ordinal);
        return i >= 0 && Number().Match(plain, i) is { Success: true } m ? Num(m.Value) : null;
    }

    private static double? Num(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;

    // df -k / du -k numbers
    private static long KiB(string kb) => long.Parse(kb, CultureInfo.InvariantCulture) * 1024;

    private static long? Size(string n, string unit)
    {
        long? mul = unit switch
        {
            "B" => 1,
            "kB" or "KB" => 1000,
            "MB" => 1000_000,
            "GB" => 1000_000_000,
            "TB" => 1000_000_000_000,
            "KiB" => 1L << 10,
            "MiB" => 1L << 20,
            "GiB" => 1L << 30,
            "TiB" => 1L << 40,
            _ => null,
        };
        return mul is { } f && Num(n) is { } v ? (long)(v * f) : null;
    }

    [GeneratedRegex(@"cpu ([\d.]+)%", RegexOptions.CultureInvariant)]
    private static partial Regex CpuLine();

    [GeneratedRegex(@"mem ([\d.]+)([A-Za-z]+)(?: / ([\d.]+)([A-Za-z]+))?", RegexOptions.CultureInvariant)]
    private static partial Regex MemLine();

    // disk used-kb free-kb [total-kb]; old wrappers send no total
    [GeneratedRegex(@"^disk (\d+) (\d+)(?: (\d+))?", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex DiskLine();

    [GeneratedRegex(@"^backup-disk (\d+) (\d+)", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex BackupDiskLine();

    [GeneratedRegex("§.", RegexOptions.CultureInvariant)]
    private static partial Regex ColorCode();

    [GeneratedRegex(@"\d+(?:\.\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex Number();
}
