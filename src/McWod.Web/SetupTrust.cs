namespace McWod.Web;

/// <summary>
/// Represents the body of POST /api/setup/trust, the answer to the server key question.
/// </summary>
internal sealed class SetupTrust
{
    /// <summary>
    /// Gets or sets a value indicating whether to trust the key and go on.
    /// </summary>
    public bool Trust { get; set; }
}
