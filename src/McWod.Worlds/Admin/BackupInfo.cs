using System.Text.RegularExpressions;

namespace McWod.Worlds.Admin;

/// <summary>
/// Describes one backup archive, which is named like world-yyyyMMdd-HHmmss.tar.gz.
/// </summary>
public sealed partial class BackupInfo
{
    /// <summary>
    /// Gets or sets the archive file name. Its form is world-restore for world backups and world-restore-auto for automatic ones.
    /// </summary>
    public string File { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the world the archive was made from, cut out of the file name.
    /// </summary>
    public string World { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets how many bytes the archive takes on the server PC.
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// Gets or sets the time the archive was written on the server PC.
    /// </summary>
    public DateTimeOffset Created { get; set; }

    /// <summary>
    /// Builds a backup from one listed archive, or returns null when the file name does not follow the pattern world-date-time.tar.gz.
    /// </summary>
    /// <param name="file">The archive file name.</param>
    /// <param name="kb">The archive size in KiB.</param>
    /// <param name="time">The write time of the archive in unix seconds.</param>
    /// <returns>
    /// The backup, or null when the file is not one of ours.
    /// </returns>
    internal static BackupInfo? FromListing(string file, long kb, long time) =>
        BackupName().Match(file) is { Success: true } m ? new BackupInfo { File = file, World = m.Groups[1].Value, SizeBytes = kb * 1024, Created = DateTimeOffset.FromUnixTimeSeconds(time) } : null;

    [GeneratedRegex(@"^(.+)-\d{8}-\d{6}\.tar\.gz$", RegexOptions.CultureInvariant)]
    private static partial Regex BackupName();
}
