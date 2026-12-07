namespace McWod.Look;

/// <summary>
/// Holds the last known values of one world.
/// </summary>
public sealed record MotdWorld
{
    /// <summary>
    /// Gets the pvp gamerule (1.21.9+), or null for an older server or when it was never asked, in which case the server property counts.
    /// </summary>
    public bool? Pvp { get; init; }

    /// <summary>
    /// Gets the in-game day as the F3 screen counts it, or null when it was never read.
    /// </summary>
    public long? Day { get; init; }

    /// <summary>
    /// Gets the world seed as text, or null when it was never read.
    /// </summary>
    public string? Seed { get; init; }

    /// <summary>
    /// Gets the size of the world folder in bytes, or null when it was never measured.
    /// </summary>
    public long? SizeBytes { get; init; }
}
