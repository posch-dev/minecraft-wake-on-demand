namespace McWod.Web;

/// <summary>
/// Represents the body of POST /api/backups/restore.
/// </summary>
/// <param name="File">The archive name as listed.</param>
/// <param name="Auto">True for an automatic backup; false for a world backup.</param>
/// <param name="World">The target world, or null; used for automatic backups only.</param>
internal sealed record RestoreRequest(string File, bool Auto, string? World);
