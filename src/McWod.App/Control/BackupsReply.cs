using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to backups with the settings, the automatic archives and their health.
/// </summary>
public sealed class BackupsReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the settings of the automatic backup.
    /// </summary>
    public BackupSettings? Settings { get; set; }

    /// <summary>
    /// Gets or sets the automatic archives, oldest first.
    /// </summary>
    public BackupInfo[] Backups { get; set; } = [];

    /// <summary>
    /// Gets or sets the time of the newest automatic backup. Null means there is none.
    /// </summary>
    public DateTimeOffset? Last { get; set; }

    /// <summary>
    /// Gets or sets the last backup trouble. Null means none.
    /// </summary>
    public string? Problem { get; set; }

    /// <summary>
    /// Gets or sets when the newest archive was last tested. Null means never.
    /// </summary>
    public DateTimeOffset? CheckedAt { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether that test passed. Null means it was never tested.
    /// </summary>
    public bool? CheckOk { get; set; }
}
