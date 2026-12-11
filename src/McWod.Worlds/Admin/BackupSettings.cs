namespace McWod.Worlds.Admin;

/// <summary>
/// Holds the settings of the automatic backup container, read from the server's .env file.
/// </summary>
public sealed class BackupSettings
{
    /// <summary>
    /// Gets or sets a value indicating whether the backup container runs together with the server.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets the hours between two backups, from 1 to 720.
    /// </summary>
    public int IntervalHours { get; set; }

    /// <summary>
    /// Gets or sets the age in days after which backups are deleted. Zero switches this off.
    /// </summary>
    public int KeepDays { get; set; }

    /// <summary>
    /// Gets or sets how many of the newest backups are kept. Zero switches this off.
    /// </summary>
    public int KeepCount { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the next backup waits until someone was online after the last one.
    /// </summary>
    public bool OnlyIfPlayed { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a backup is made before auto-sleep when the world changed since the last one.
    /// </summary>
    public bool OnSleep { get; set; }

    /// <summary>
    /// Gets or sets the comma separated glob patterns that are left out of the archive.
    /// </summary>
    public string Excludes { get; set; } = string.Empty;
}
