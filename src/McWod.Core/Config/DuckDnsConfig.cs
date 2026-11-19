namespace McWod.Core.Config;

/// <summary>
/// Keeps the DuckDNS record on the current IP.
/// </summary>
public sealed class DuckDnsConfig
{
    /// <summary>
    /// Gets or sets a value indicating whether off by default.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets subdomain only, no .duckdns.org.
    /// </summary>
    public string Domain { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the DuckDNS account token. Secret, never written to logs.
    /// </summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets how many hours pass between DuckDNS updates. Defaults to 6.
    /// </summary>
    public int UpdateIntervalHours { get; set; } = 6;
}
