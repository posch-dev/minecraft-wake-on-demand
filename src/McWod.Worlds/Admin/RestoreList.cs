namespace McWod.Worlds.Admin;

/// <summary>
/// Builds the list of backups one can restore a world from, with both kinds in one list.
/// </summary>
public static class RestoreList
{
    /// <summary>
    /// Merges the world backups and the automatic backups into one list, newest first.
    /// </summary>
    /// <param name="worldBackups">The backups from the worlds list, restored with world-restore.</param>
    /// <param name="autoBackups">The backups from the backups overview, restored with world-restore-auto.</param>
    /// <returns>
    /// The restore choices, without the nether and end archives of a replaced world because they have no level.dat to restore from.
    /// </returns>
    public static IReadOnlyList<RestoreChoice> Choices(IEnumerable<BackupInfo> worldBackups, IEnumerable<BackupInfo> autoBackups) =>
    [
        .. worldBackups.Where(b => !b.World.EndsWith("_nether", StringComparison.Ordinal) && !b.World.EndsWith("_the_end", StringComparison.Ordinal)).Select(b => new RestoreChoice(b, false))
            .Concat(autoBackups.Select(b => new RestoreChoice(b, true)))
            .OrderByDescending(c => c.Backup.Created),
    ];
}
