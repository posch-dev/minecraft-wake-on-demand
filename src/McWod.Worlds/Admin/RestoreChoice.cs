using McWod.Core.Dashboard;

namespace McWod.Worlds.Admin;

/// <summary>
/// Describes one line of the restore list: a backup and whether it is an automatic one.
/// </summary>
/// <param name="Backup">The backup archive.</param>
/// <param name="Auto">True for an automatic backup, restored with world-restore-auto where the target world is picked; otherwise, false for a world backup, restored with world-restore.</param>
public sealed record RestoreChoice(BackupInfo Backup, bool Auto)
{
    /// <summary>
    /// Gets the wrapper command that restores this archive, which depends on whether it is automatic or a world backup.
    /// </summary>
    public string Command => Auto ? "world-restore-auto" : "world-restore";

    /// <summary>
    /// Gets the text of the list line, which shows date, kind, world and size.
    /// </summary>
    public string Label => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Backup.Created.LocalDateTime:yyyy-MM-dd HH:mm}  {(Auto ? "auto " : "world")}  {(Auto ? string.Empty : Backup.World),-20} {Fmt.Bytes(Backup.SizeBytes),6}");
}
