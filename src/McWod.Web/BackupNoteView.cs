namespace McWod.Web;

/// <summary>
/// Answer of GET /api/worlds/backup-note: the last backup as the dialogs say it.
/// </summary>
/// <param name="Note">The text that names the time of the last backup.</param>
internal sealed record BackupNoteView(string Note);
