namespace McWod.App.WebLogin;

/// <summary>
/// Holds what web-login.json contains.
/// </summary>
public sealed class WebLoginData
{
    /// <summary>
    /// Gets or sets the password hash. Null means no password is set yet.
    /// </summary>
    public PasswordHash? Password { get; set; }

    /// <summary>
    /// Gets or sets the logged-in browsers.
    /// </summary>
    public List<WebSession> Sessions { get; set; } = [];
}
