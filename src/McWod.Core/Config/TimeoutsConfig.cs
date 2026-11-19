namespace McWod.Core.Config;

/// <summary>
/// Waiting limits and retry delays of the wake process, all in seconds.
/// </summary>
public sealed class TimeoutsConfig
{
    /// <summary>
    /// Gets or sets how many seconds to wait for the PC to boot and answer SSH. Defaults to 90.
    /// </summary>
    public int Boot { get; set; } = 90;

    /// <summary>
    /// Gets or sets wait for the MC port after container start.
    /// </summary>
    public int McReady { get; set; } = 30;

    /// <summary>
    /// Gets or sets the minimum seconds between two wake attempts. Defaults to 10.
    /// </summary>
    public int BootCooldown { get; set; } = 10;

    /// <summary>
    /// Gets or sets wait after a failed wake, doubles per failure.
    /// </summary>
    public int BootFailureBackoff { get; set; } = 60;

    /// <summary>
    /// Gets or sets the upper limit in seconds for the growing delay between failed wake attempts. Defaults to 900.
    /// </summary>
    public int BootMaxBackoff { get; set; } = 900;
}
