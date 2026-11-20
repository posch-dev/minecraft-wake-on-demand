using Renci.SshNet;
using Renci.SshNet.Common;

namespace McWod.Remote.Ssh;

/// <summary>
/// SSH.NET password login, host key is shown to the user first.
/// </summary>
public sealed class PasswordSession : IPasswordSession
{
    private readonly SshClient _client;
    private readonly EventHandler<HostKeyEventArgs> _verify;

    private PasswordSession(SshClient client, EventHandler<HostKeyEventArgs> verify)
    {
        _client = client;
        _verify = verify;
    }

    /// <summary>
    /// Connects, blocks (runs host key confirm on the calling thread).
    /// </summary>
    /// <param name="host">The IP address of the server PC.</param>
    /// <param name="port">The SSH port.</param>
    /// <param name="user">The login name.</param>
    /// <param name="password">The password, which is used for this login only and never stored or logged.</param>
    /// <param name="knownHosts">The path of the known_hosts file, to which a confirmed key is added.</param>
    /// <param name="confirm">The callback that receives the key type and fingerprint and returns true to trust the key.</param>
    /// <param name="timeout">The time limit for the connection attempt.</param>
    /// <returns>
    /// The open password session.
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the connection fails, the password is wrong, or the host key is refused or changed.</exception>
    public static PasswordSession Connect(string host, int port, string user, string password, string knownHosts, Func<string, string, bool> confirm, TimeSpan timeout)
    {
        var info = new ConnectionInfo(host, port, user, new PasswordAuthenticationMethod(user, password), new KeyboardInteractiveAuthenticationMethod(user))
        {
            Timeout = timeout,
        };
        var ki = info.AuthenticationMethods.OfType<KeyboardInteractiveAuthenticationMethod>().Single();
        ki.AuthenticationPrompt += (_, e) =>
        {
            foreach (var p in e.Prompts)
            {
                p.Response = password;
            }
        };

        var client = new SshClient(info);
        SshFailedException? hostKeyError = null;
        EventHandler<HostKeyEventArgs> verify = (_, e) =>
        {
            try
            {
                KnownHosts.Verify(knownHosts, "ask", host, port, e.HostKeyName, e.HostKey, confirm);
            }
            catch (SshFailedException ex)
            {
                hostKeyError = ex;
                e.CanTrust = false;
            }
        };
        client.HostKeyReceived += verify;

        try
        {
            client.Connect();
            return new PasswordSession(client, verify);
        }
        catch (Exception e) when (e is SshException or System.Net.Sockets.SocketException)
        {
            client.Dispose();
            throw hostKeyError ?? new SshFailedException($"login as {user} on {host}:{port} failed: {e.Message}", e);
        }
    }

    /// <inheritdoc/>
    public Task<SshResult> RunAsync(string command, CancellationToken ct = default)
    {
        try
        {
            using var cmd = _client.CreateCommand(command);
            cmd.CommandTimeout = TimeSpan.FromSeconds(30);
            cmd.Execute();
            return Task.FromResult(new SshResult(cmd.ExitStatus ?? -1, (cmd.Result + cmd.Error).Trim())); // sync on purpose, confirm UI lives on this thread
        }
        catch (Exception e) when (e is SshException or System.Net.Sockets.SocketException)
        {
            throw new SshFailedException($"command failed: {e.Message}", e);
        }
    }

    /// <inheritdoc/>
    public Task UploadAsync(string path, byte[] content, CancellationToken ct = default)
    {
        try
        {
            using var sftp = new SftpClient(_client.ConnectionInfo);
            sftp.HostKeyReceived += _verify; // the key was confirmed on connect, the password must not go to another one
            sftp.Connect();
            var dir = path[..path.LastIndexOf('/')];
            if (!sftp.Exists(dir))
            {
                sftp.CreateDirectory(dir);
            }

            using var ms = new MemoryStream(content);
            sftp.UploadFile(ms, path, true);
            return Task.CompletedTask;
        }
        catch (Exception e) when (e is SshException or System.Net.Sockets.SocketException)
        {
            throw new SshFailedException($"upload to {path} failed: {e.Message}", e);
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _client.Dispose();
}
