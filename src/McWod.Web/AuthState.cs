namespace McWod.Web;

/// <summary>
/// Answer of GET /api/auth: what the login page needs.
/// </summary>
internal sealed class AuthState
{
    /// <summary>
    /// Gets or sets a value indicating whether a web password is set; false means "mcwod web-password" has not been run yet.
    /// </summary>
    public bool HasPassword { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the cookie belongs to a live session.
    /// </summary>
    public bool LoggedIn { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether no login is in force (localhost, or LAN with the password off).
    /// </summary>
    public bool Open { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the app is in setup mode, where only the setup page is served and LoggedIn means the setup token was entered.
    /// </summary>
    public bool Setup { get; set; }

    /// <summary>
    /// Gets or sets the token for the X-CSRF-Token header, set only when logged in.
    /// </summary>
    public string? Csrf { get; set; }
}
