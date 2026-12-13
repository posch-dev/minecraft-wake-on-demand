namespace McWod.Web;

/// <summary>
/// Represents the body of POST /api/setup/unlock.
/// </summary>
internal sealed class SetupUnlock
{
    /// <summary>
    /// Gets or sets the setup token from the link or the field.
    /// </summary>
    public string Token { get; set; } = string.Empty;
}
