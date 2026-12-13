namespace McWod.Web;

/// <summary>
/// Describes a server host key that the user has to confirm.
/// </summary>
/// <param name="Type">The key type, such as ssh-ed25519.</param>
/// <param name="Fingerprint">The SHA256 fingerprint of the key.</param>
internal sealed record HostKeyAsk(string Type, string Fingerprint);
