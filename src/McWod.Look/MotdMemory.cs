namespace McWod.Look;

/// <summary>
/// Holds the last values read from the server PC, kept in a file for the time it sleeps.
/// </summary>
public sealed record MotdMemory
{
    /// <summary>
    /// Gets the server.properties and env.* entries the variables read, keyed by property name.
    /// </summary>
    public Dictionary<string, string> Props { get; init; } = [];

    /// <summary>
    /// Gets the last reported ticks per second, or null when the server does not report it.
    /// </summary>
    public double? Tps { get; init; }

    /// <summary>
    /// Gets the time of the newest automatic backup, or null when none was seen.
    /// </summary>
    public DateTimeOffset? LastBackup { get; init; }

    /// <summary>
    /// Gets the last known values per world, keyed by world directory name.
    /// </summary>
    public Dictionary<string, MotdWorld> Worlds { get; init; } = [];
}
