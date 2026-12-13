namespace McWod.App.WebLogin;

/// <summary>
/// Holds the content of web-setup.json: the token of the running web setup and its port.
/// </summary>
public sealed class WebSetupData
{
    /// <summary>
    /// Gets or sets the setup token, for example ABCD-EFGH.
    /// </summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the port the setup page runs on.
    /// </summary>
    public int Port { get; set; }

    /// <summary>
    /// Gets or sets the setup state. Null means nothing is saved yet, and a new token starts clean.
    /// </summary>
    public SetupProgress? Progress { get; set; }
}
