namespace McWod.Core.Config;

/// <summary>
/// Free space warning on the server PC, low = below both percent and GB, 0 = that part off, both 0 = warning off.
/// </summary>
public sealed class DiskConfig
{
    /// <summary>
    /// Gets or sets percent of the disk that must stay free.
    /// </summary>
    public int MinPercent { get; set; } = 10;

    /// <summary>
    /// Gets or sets GB (2^30 bytes) that must stay free.
    /// </summary>
    public int MinGb { get; set; } = 5;
}
