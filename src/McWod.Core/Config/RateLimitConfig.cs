namespace McWod.Core.Config;

/// <summary>
/// Limits how many connections one IP address may open per minute before the proxy refuses it.
/// </summary>
public sealed class RateLimitConfig
{
    /// <summary>
    /// Gets or sets a value indicating whether off = no limit.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets max connections per IP per minute.
    /// </summary>
    public int MaxPerMinute { get; set; } = 30;
}
