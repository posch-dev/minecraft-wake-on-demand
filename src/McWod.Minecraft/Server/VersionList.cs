namespace McWod.Minecraft.Server;

/// <summary>
/// One fetched version list and when it was fetched.
/// </summary>
public sealed class VersionList
{
    /// <summary>
    /// Gets or sets the time the list was fetched, used to decide when it is stale.
    /// </summary>
    public DateTimeOffset At { get; set; }

    /// <summary>
    /// Gets or sets the versions, with the entry latest first and the rest newest first.
    /// </summary>
    public string[] List { get; set; } = [];
}
