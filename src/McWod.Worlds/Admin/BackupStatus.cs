using McWod.Core.Dashboard;

namespace McWod.Worlds.Admin;

/// <summary>
/// Builds the two status lines under the backup settings, which tell about the last check and the last backup.
/// </summary>
public static class BackupStatus
{
    /// <summary>
    /// Builds the text and colour tone of the last-check and last-backup lines from the archive list, the last problem and the last test.
    /// </summary>
    /// <param name="backups">The backup archives, oldest first.</param>
    /// <param name="problem">The trouble of the last backup, or null when there was none.</param>
    /// <param name="checkedAt">When the archive was last tested, or null when it never was.</param>
    /// <param name="checkOk">The result of that test, or null when there is none.</param>
    /// <param name="now">The current time, which the ages are measured against.</param>
    /// <returns>
    /// The text and the colour tone of each of the two lines.
    /// </returns>
    public static IReadOnlyList<(string Text, Tone Tone)> Lines(IReadOnlyList<BackupInfo> backups, string? problem, DateTimeOffset? checkedAt, bool? checkOk, DateTimeOffset now)
    {
        var check = checkedAt is { } c
            ? ($"Last check: {Fmt.When(c, now)}, {(checkOk == false ? "archive broken" : "ok")}", checkOk == false ? Tone.Bad : Tone.Good)
            : ("Last check: never", Tone.Muted);
        var last = backups.Count == 0 ? null : backups.MaxBy(b => b.Created);
        var made = last is null ? "Last backup: none yet" : $"Last backup: {Fmt.When(last.Created, now)}, {Fmt.Bytes(last.SizeBytes)}";
        return
        [
            check,
            problem is null ? (made + (last is null ? string.Empty : ", ok"), last is null ? Tone.Muted : Tone.Good) : ($"{made}, failed: {problem}", Tone.Bad),
        ];
    }
}
