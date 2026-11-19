namespace McWod.Core.Config;

/// <summary>
/// Settings for reaching the server PC over SSH.
/// </summary>
public sealed class SshConfig
{
    /// <summary>
    /// Gets or sets the user name for SSH logins on the server PC.
    /// </summary>
    public string User { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the SSH port of the server PC. Defaults to 22.
    /// </summary>
    public int Port { get; set; } = 22;

    /// <summary>
    /// Gets or sets private key, empty = ~/.ssh/mcwod_ed25519.
    /// </summary>
    public string KeyPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the SSH host key policy, accept-new or yes.
    /// </summary>
    public string StrictHostKey { get; set; } = "accept-new";

    /// <summary>
    /// Gets or sets known_hosts file, empty = ~/.ssh/known_hosts.
    /// </summary>
    public string KnownHosts { get; set; } = string.Empty;
}
