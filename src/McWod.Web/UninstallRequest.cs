namespace McWod.Web;

/// <summary>
/// Represents the body of POST /api/uninstall.
/// </summary>
internal sealed class UninstallRequest
{
    /// <summary>
    /// Gets or sets the confirmation word the user typed.
    /// </summary>
    public string Word { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the web password, which is needed when one is set.
    /// </summary>
    public string Password { get; set; } = string.Empty;
}
