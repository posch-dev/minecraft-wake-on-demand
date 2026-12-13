using McWod.Core.Config;

namespace McWod.Web;

/// <summary>
/// Represents the body of the setup calls: the answers so far and a password that depends on the call.
/// </summary>
internal sealed class SetupRequest
{
    /// <summary>
    /// Gets or sets the answers of the form.
    /// </summary>
    public ConfigDraft Draft { get; set; } = new();

    /// <summary>
    /// Gets or sets a password. For ssh it is the password of the server PC user, used once, and for save it is the new web password.
    /// </summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the user agreed to replace the existing config on save.
    /// </summary>
    public bool Replace { get; set; }
}
