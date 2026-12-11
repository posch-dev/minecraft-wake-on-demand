namespace McWod.Worlds.Admin;

/// <summary>
/// Describes what went wrong with backups lately, for the dashboard and the control API.
/// </summary>
public sealed record BackupHealth
{
    /// <summary>
    /// Gets the text of the last backup failure, or null when all is fine.
    /// </summary>
    public string? Problem { get; init; }

    /// <summary>
    /// Gets when the current <see cref="Problem"/> was first seen, or null while there is none.
    /// </summary>
    public DateTimeOffset? ProblemSince { get; init; }

    /// <summary>
    /// Gets when an archive was last tested, or null when none was tested yet.
    /// </summary>
    public DateTimeOffset? CheckedAt { get; init; }

    /// <summary>
    /// Gets the name of the archive the last test read through, or null when none was tested yet.
    /// </summary>
    public string? CheckedFile { get; init; }

    /// <summary>
    /// Gets a value indicating whether the last archive test found the archive readable. It is true before any test.
    /// </summary>
    public bool CheckOk { get; init; } = true;
}
