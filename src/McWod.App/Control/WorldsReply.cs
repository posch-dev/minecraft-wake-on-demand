using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to worlds with the world directories and world backups.
/// </summary>
public sealed class WorldsReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the worlds found in the server directory.
    /// </summary>
    public WorldInfo[] Worlds { get; set; } = [];

    /// <summary>
    /// Gets or sets the world backups, oldest first.
    /// </summary>
    public BackupInfo[] Backups { get; set; } = [];
}
