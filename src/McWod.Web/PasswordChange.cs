namespace McWod.Web;

/// <summary>
/// Represents the body of POST /api/auth/password.
/// </summary>
internal sealed class PasswordChange
{
    /// <summary>
    /// Gets or sets the current password.
    /// </summary>
    public string Current { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets replacement password that takes effect once the change succeeds.
    /// </summary>
    public string NewPassword { get; set; } = string.Empty;
}
