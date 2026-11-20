using McWod.Core.Config;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.Remote.Ssh;

/// <summary>
/// First sign-in to the server PC with a password: sets up McWOD's own restricted key access.
/// </summary>
public static class ServerAccess
{
    /// <summary>
    /// Installs the access key on the server PC. Blocks and asks the host key question on the calling thread.
    /// </summary>
    /// <param name="host">The IP address of the server PC.</param>
    /// <param name="port">The SSH port.</param>
    /// <param name="user">The login name on the server PC.</param>
    /// <param name="password">The password, which is used once and never stored.</param>
    /// <param name="container">The name of the Docker container.</param>
    /// <param name="confirm">The callback that receives the key type and fingerprint and returns true to trust the key.</param>
    /// <exception cref="SshFailedException">Thrown when the login or the install fails, or when the host key is not trusted.</exception>
    public static void Install(string host, int port, string user, string password, string container, Func<string, string, bool> confirm)
    {
        var publicKey = SshKey.Ensure(SshNetRunner.ResolvePath(string.Empty, SshKey.DefaultName));
        var trusted = true;
        try
        {
            using var session = PasswordSession.Connect(
                host,
                port,
                user,
                password,
                SshNetRunner.ResolvePath(string.Empty, "known_hosts"),
                (type, fp) => trusted = confirm(type, fp),
                TimeSpan.FromSeconds(15));
            var runner = new SshNetRunner(new SshConfig { User = user, Port = port }, host, NullLogger<SshNetRunner>.Instance);
            SshSetup.InstallAsync(session, runner, publicKey, container).GetAwaiter().GetResult();
        }
        catch (SshFailedException) when (!trusted)
        {
            throw new SshFailedException("You did not trust the server key, nothing was changed. Sign in again to retry.");
        }
    }
}
