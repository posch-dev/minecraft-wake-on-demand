namespace McWod.Web;

/// <summary>
/// Body of POST /api/auth/login.
/// </summary>
internal sealed class LoginRequest
{
    /// <summary>
    /// Gets or sets the password the visitor typed on the login page.
    /// </summary>
    public string Password { get; set; } = string.Empty;
}
