namespace McWod.App.WebLogin;

/// <summary>
/// Represents one logged-in browser. Only the hash of its token is stored.
/// </summary>
public sealed class WebSession
{
    /// <summary>
    /// Gets or sets the SHA-256 of the cookie token, as hex.
    /// </summary>
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the CSRF token, which must come back in the X-CSRF-Token header on writes.
    /// </summary>
    public string Csrf { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the time after which the session is logged out.
    /// </summary>
    public DateTimeOffset Expires { get; set; }
}
