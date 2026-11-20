using Renci.SshNet.Common;

namespace McWod.Remote.Ssh;

/// <summary>
/// SSH.NET errors in words a non-admin gets, plus what to do.
/// </summary>
public static class SshErrorText
{
    /// <summary>
    /// Turns a failed login or setup into a text a user can act on.
    /// </summary>
    /// <param name="e">The failure to describe.</param>
    /// <param name="host">The server PC as the user typed it.</param>
    /// <param name="port">The SSH port that was tried.</param>
    /// <returns>
    /// One or two sentences that describe the failure for the user.
    /// </returns>
    public static string Explain(SshFailedException e, string host, int port = 22) => e.InnerException switch
    {
        SshAuthenticationException => "Wrong user name or password. Check both and try again.",
        System.Net.Sockets.SocketException or SshConnectionException or SshOperationTimeoutException =>
            $"Cannot reach {host} on port {port}. Is the PC on, is the IP and the port right and is an SSH server running on it? (Linux: install openssh-server, Windows: turn on OpenSSH Server)",
        _ => e.Message,
    };
}
