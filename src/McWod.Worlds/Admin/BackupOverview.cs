using System.Globalization;

namespace McWod.Worlds.Admin;

/// <summary>
/// Holds the backup settings and the automatic backups, which cover the whole server folder and not just one world.
/// </summary>
/// <param name="Settings">The current backup settings.</param>
/// <param name="Backups">The backup files, oldest first.</param>
public sealed record BackupOverview(BackupSettings Settings, IReadOnlyList<BackupInfo> Backups)
{
    /// <summary>
    /// Gets the time of the newest backup, or null when there is none yet.
    /// </summary>
    public DateTimeOffset? Last => Backups.Count == 0 ? null : Backups.Max(b => b.Created);

    /// <summary>
    /// Reads the output of the wrapper's backup-get call into settings and archive list.
    /// </summary>
    /// <param name="text">The output of the wrapper call.</param>
    /// <returns>
    /// The overview with the settings and the backups.
    /// </returns>
    internal static BackupOverview Parse(string text)
    {
        var s = new BackupSettings();
        var files = new List<BackupInfo>();
        foreach (var p in text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split(' ')))
        {
            if (p[0] == "setting" && p.Length == 3)
            {
                var on = p[2] == "on";
                _ = int.TryParse(p[2], CultureInfo.InvariantCulture, out var n);
                switch (p[1])
                {
                    case "enabled": s.Enabled = on; break;
                    case "interval-hours": s.IntervalHours = n; break;
                    case "keep-days": s.KeepDays = n; break;
                    case "keep-count": s.KeepCount = n; break;
                    case "only-if-played": s.OnlyIfPlayed = on; break;
                    case "on-sleep": s.OnSleep = on; break;
                    case "exclude": s.Excludes = p[2]; break;
                    default: break;
                }
            }
            else if (p[0] == "backup" && p.Length == 4 && long.TryParse(p[2], CultureInfo.InvariantCulture, out var kb) && long.TryParse(p[3], CultureInfo.InvariantCulture, out var t)
                && BackupInfo.FromListing(p[1], kb, t) is { } b)
            {
                files.Add(b);
            }
        }

        return new BackupOverview(s, [.. files.OrderBy(b => b.Created)]);
    }
}
