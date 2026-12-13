using McWod.Remote.Ssh;

namespace McWod.App.Check;

/// <summary>
/// Sets up the restricted ssh access for setup, signing in once with the password.
/// </summary>
public static class AccessSetup
{
    /// <summary>
    /// Signs in with the password and installs the key and the wrapper on the server PC.
    /// </summary>
    /// <param name="host">The address of the server PC.</param>
    /// <param name="port">The SSH port.</param>
    /// <param name="user">The user on the server PC.</param>
    /// <param name="password">The password of that user, used once.</param>
    /// <param name="container">The Docker container name.</param>
    /// <param name="confirm">The callback asked with key type and fingerprint; it returns true to trust the key.</param>
    /// <exception cref="AccessFailedException">Thrown when SSH fails; the message says why.</exception>
    public static void Install(string host, int port, string user, string password, string container, Func<string, string, bool> confirm)
    {
        try
        {
            ServerAccess.Install(host, port, user, password, container, confirm);
        }
        catch (SshFailedException e)
        {
            throw new AccessFailedException(SshErrorText.Explain(e, host, port), e);
        }
    }
}
