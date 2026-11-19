namespace McWod.Core.Config;

/// <summary>
/// Settings of the proxy the players connect to while the server sleeps: address, port and rate limit.
/// </summary>
public sealed class WatcherConfig
{
    /// <summary>
    /// Gets or sets the IP address the proxy listens on while the server sleeps. Defaults to all interfaces.
    /// </summary>
    public string ListenAddress { get; set; } = "0.0.0.0";

    /// <summary>
    /// Gets or sets the TCP port the proxy listens on while the server sleeps. Defaults to 25565.
    /// </summary>
    public int ListenPort { get; set; } = 25565;

    /// <summary>
    /// Gets or sets accepted hostnames, empty = no filter (or DuckDNS domain when enabled).
    /// </summary>
    public List<string> AllowedHostnames { get; set; } = new();

    /// <summary>
    /// Gets or sets the per-IP limit for connection attempts that can trigger a wake.
    /// </summary>
    public RateLimitConfig RateLimit { get; set; } = new();
}
