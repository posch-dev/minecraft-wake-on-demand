using McWod.Core.Dashboard;

namespace McWod.App.Settings;

/// <summary>
/// Builds the backup hint shown under risky changes such as a version or type change or a world delete.
/// </summary>
public static class BackupAdvice
{
    /// <summary>
    /// Gets the first sentence the confirm dialogs show about backups.
    /// </summary>
    public const string Text = "Risky change. Make a backup first (Backups page, Backup now).";

    /// <summary>
    /// Builds the backup hint followed by when the last backup was made.
    /// </summary>
    /// <param name="last">The newest backup, or null when there is none or it is unknown.</param>
    /// <param name="now">The current time.</param>
    /// <param name="known">True when the backups could be read; otherwise, false.</param>
    /// <returns>
    /// The hint as two lines.
    /// </returns>
    public static string Note(DateTimeOffset? last, DateTimeOffset now, bool known = true) =>
        Text + "\n" + (!known ? "Last backup: unknown." : last is { } t ? $"Last backup: {Fmt.Duration(now - t)} ago." : "Last backup: none found.");
}
