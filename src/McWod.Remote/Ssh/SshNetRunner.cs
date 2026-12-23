using McWod.Core.Config;
using McWod.Core.Events;
using Microsoft.Extensions.Logging;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace McWod.Remote.Ssh;

/// <summary>
/// Runs commands over SSH.NET with key authentication and a known_hosts check.
/// </summary>
public sealed partial class SshNetRunner : ISshRunner
{
    private const int MaxShown = 60;
    private const int PartSize = 8 * 1024 * 1024;

    // longest wait for a connection, also the keep-alive beat
    private static readonly TimeSpan Connect = TimeSpan.FromSeconds(30);

    // sshd drops logins at random from 10 open ones on (MaxStartups)
    private static readonly SemaphoreSlim Logins = new(5);

    private readonly SshConfig _cfg;
    private readonly string _host;
    private readonly int _port;
    private readonly ILogger<SshNetRunner> _log;
    private readonly SharedConnection<SshClient> _shared;

    /// <summary>
    /// Initializes a new instance of the <see cref="SshNetRunner"/> class. Takes the SSH settings and the host to connect to.
    /// </summary>
    /// <param name="cfg">The SSH configuration with the user, key and host key policy.</param>
    /// <param name="host">The IP address of the server PC.</param>
    /// <param name="log">The logger.</param>
    /// <param name="port">The SSH port, or null to use the one from the configuration; tests pass their own.</param>
    public SshNetRunner(SshConfig cfg, string host, ILogger<SshNetRunner> log, int? port = null)
    {
        _cfg = cfg;
        _host = host;
        _log = log;
        _port = port ?? cfg.Port;
        _shared = new SharedConnection<SshClient>(t => Open(t, CancellationToken.None), c => c.IsConnected, TimeProvider.System);
    }

    /// <summary>
    /// Ssh_command, ssh_failed for the log (command + exit, no output).
    /// </summary>
    public event EventHandler<WebhookEvent>? Notable;

    /// <summary>
    /// Expands a leading tilde to the home directory and replaces an empty path with the default under home.
    /// </summary>
    /// <param name="path">The configured key path, which may be empty or start with a tilde.</param>
    /// <param name="fallback">The file name under ~/.ssh used when no path is configured.</param>
    /// <returns>
    /// The absolute path of the key file.
    /// </returns>
    public static string ResolvePath(string path, string fallback)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (path.Length == 0)
        {
            return Path.Combine(home, ".ssh", fallback);
        }

        return path == "~" || path.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(home, path[1..].TrimStart('/')) : path;
    }

    /// <inheritdoc/>
    public Task<SshResult> RunAsync(string command, TimeSpan timeout, CancellationToken ct = default) =>
        Task.Run(() => Noted(command, () => Shared(command, timeout, ct)), ct);

    /// <inheritdoc/>
    public Task<SshResult> PipeAsync(string command, Stream input, TimeSpan timeout, CancellationToken ct = default) =>
        Task.Run(() => With(timeout, c => Pipe(c, command, input, timeout), ct), ct);

    /// <inheritdoc/>
    public Task<SshResult> ReadAsync(string command, Stream output, CancellationToken ct = default) =>
        Task.Run(() => Noted(command, () => With(Timeout.InfiniteTimeSpan, c => Read(c, command, output, ct), ct)), ct);

    /// <inheritdoc/>
    public Task<SshResult> StreamAsync(string command, Action<string> line, CancellationToken ct = default) =>
        Task.Run(
            () =>
            {
                try
                {
                    return Noted(command, () => With(Timeout.InfiniteTimeSpan, c => Stream(c, command, line), ct));
                }
                finally
                {
                    // an uninstall takes the key away, the next command has to log in again to notice
                    _shared.Drop();
                }
            },
            ct);

    /// <summary>
    /// Known_hosts check, logs learned keys and keys taken unchecked (strict_host_key: no).
    /// </summary>
    /// <param name="knownHosts">The resolved path of the known_hosts file.</param>
    /// <param name="keyType">The host key type, for example "ssh-ed25519".</param>
    /// <param name="key">The host key as a byte blob.</param>
    /// <exception cref="SshFailedException">Thrown when the host key is rejected.</exception>
    internal void CheckHostKey(string knownHosts, string keyType, byte[] key)
    {
        var learned = KnownHosts.Verify(knownHosts, _cfg.StrictHostKey, _host, _port, keyType, key);
        var fp = KnownHosts.Fingerprint(key);
        if (learned)
        {
            LogLearnedKey(_log, _host, keyType, fp);
        }

        if (_cfg.StrictHostKey == "no")
        {
            LogUncheckedKey(_log, _host, keyType, fp);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "learned host key for {Host} ({KeyType}) {Fingerprint}")]
    private static partial void LogLearnedKey(ILogger logger, string host, string keyType, string fingerprint);

    [LoggerMessage(Level = LogLevel.Warning, Message = "accepting unverified host key for {Host} ({KeyType}) {Fingerprint}, strict_host_key is no")]
    private static partial void LogUncheckedKey(ILogger logger, string host, string keyType, string fingerprint);

    private static PrivateKeyFile LoadKey(string path)
    {
        if (!File.Exists(path))
        {
            throw new SshFailedException($"no SSH key at {path}, create one with: ssh-keygen -t ed25519 -f {path} -N \"\"");
        }

        // like OpenSSH, an unattended service must not use a key others can read
        if (SshKey.OthersCanRead(path))
        {
            throw new SshFailedException($"SSH key {path} is readable by other users, fix it with: chmod 600 {path}");
        }

        return SshKey.Load(path);
    }

    private static async Task<SshResult> ExecAsync(SshClient client, string command, TimeSpan timeout, CancellationToken ct)
    {
        using var cmd = client.CreateCommand(command);
        cmd.CommandTimeout = timeout;
        await cmd.ExecuteAsync(ct).ConfigureAwait(false);
        return new SshResult(cmd.ExitStatus ?? -1, (cmd.Result + cmd.Error).Trim());
    }

    // stdin is closed after the copy, that is the end of file for the wrapper
    private static SshResult Pipe(SshClient client, string command, Stream input, TimeSpan timeout)
    {
        using var cmd = client.CreateCommand(command);
        cmd.CommandTimeout = timeout;
        var run = cmd.ExecuteAsync(CancellationToken.None);
        using (var stdin = cmd.CreateInputStream())
        {
            input.CopyTo(stdin);
        }

        run.GetAwaiter().GetResult();
        return new SshResult(cmd.ExitStatus ?? -1, (cmd.Result + cmd.Error).Trim());
    }

    // no command timeout, runs until it ends or the connection is dropped
    private static SshResult Stream(SshClient client, string command, Action<string> line)
    {
        using var cmd = client.CreateCommand(command);
        var run = cmd.ExecuteAsync(CancellationToken.None);
        using var reader = new StreamReader(cmd.OutputStream);
        string? l;
        while ((l = reader.ReadLine()) is not null)
        {
            line(l);
        }

        run.GetAwaiter().GetResult();
        return new SshResult(cmd.ExitStatus ?? -1, cmd.Error.Trim());
    }

    // SSH.NET buffers whatever a slow receiver has not taken yet, so only one part is asked for at a time
    private static SshResult Read(SshClient client, string command, Stream output, CancellationToken ct)
    {
        for (var offset = 0L; ; offset += PartSize)
        {
            using var cmd = client.CreateCommand(FormattableString.Invariant($"{command} {offset} {PartSize}"));
            var run = cmd.ExecuteAsync(CancellationToken.None);
            var got = CopyAsync(cmd.OutputStream, output, ct).GetAwaiter().GetResult();
            run.GetAwaiter().GetResult();
            if (cmd.ExitStatus != 0 || got < PartSize)
            {
                return new SshResult(cmd.ExitStatus ?? -1, cmd.Error.Trim());
            }
        }
    }

    // async copy, an http response body refuses sync writes
    private static async Task<long> CopyAsync(Stream input, Stream output, CancellationToken ct)
    {
        var buffer = new byte[81920];
        var total = 0L;
        int n;
        while ((n = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
            total += n;
        }

        return total;
    }

    private static bool IsTrouble(Exception e) =>
        e is SshException or System.Net.Sockets.SocketException or ObjectDisposedException or IOException or TimeoutException;

    private static void Login(SshClient client, CancellationToken ct)
    {
        Logins.Wait(ct);
        try
        {
            client.Connect();
        }
        finally
        {
            Logins.Release();
        }
    }

    // key auth, so commands hold no secret; output can be long, only the exit goes in
    private SshResult Noted(string command, Func<SshResult> run)
    {
        var shown = command.Length > MaxShown ? command[..MaxShown] + "…" : command;
        try
        {
            var r = run();
            Notable?.Invoke(this, new WebhookEvent { Name = "ssh_command", Reason = $"{shown} (exit {r.ExitCode})" });
            return r;
        }
        catch (SshFailedException e)
        {
            Notable?.Invoke(this, new WebhookEvent { Name = "ssh_failed", Reason = $"{shown}: {e.Message}" });
            throw;
        }
    }

    // one login for all short commands, see SharedConnection
    private SshResult Shared(string command, TimeSpan timeout, CancellationToken ct) =>
        Mapped(() => _shared.UseAsync(timeout, c => ExecAsync(c, command, timeout, ct), ct).GetAwaiter().GetResult(), ct);

    // own connection, cancel drops it
    private SshResult With(TimeSpan timeout, Func<SshClient, SshResult> body, CancellationToken ct)
    {
        using var client = Open(timeout, ct);
        using var reg = ct.Register(client.Dispose);
        return Mapped(() => body(client), ct);
    }

    private SshResult Mapped(Func<SshResult> run, CancellationToken ct)
    {
        try
        {
            return run();
        }
        catch (Exception e) when (IsTrouble(e))
        {
            ct.ThrowIfCancellationRequested();
            throw Failed(e);
        }
    }

    private SshFailedException Failed(Exception e) => new($"SSH to {_host}:{_port} failed: {e.Message}", e);

    // connect with key + host key check, map errors
    private SshClient Open(TimeSpan timeout, CancellationToken ct)
    {
        using var key = LoadKey(ResolvePath(_cfg.KeyPath, SshKey.DefaultName));
        var knownHosts = ResolvePath(_cfg.KnownHosts, "known_hosts");
        var info = new ConnectionInfo(_host, _port, _cfg.User, new PrivateKeyAuthenticationMethod(_cfg.User, key)) { Timeout = timeout == Timeout.InfiniteTimeSpan || timeout > Connect ? Connect : timeout };

        // without it a dead server PC is never noticed while a command is silent
        var client = new SshClient(info) { KeepAliveInterval = Connect };

        SshFailedException? hostKeyError = null;
        client.HostKeyReceived += (_, e) =>
        {
            try
            {
                CheckHostKey(knownHosts, e.HostKeyName, e.HostKey);
            }
            catch (SshFailedException ex)
            {
                hostKeyError = ex;
                e.CanTrust = false;
            }
        };

        using var reg = ct.Register(client.Dispose);
        try
        {
            Login(client, ct);
            return client;
        }
        catch (Exception e)
        {
            client.Dispose();
            if (!IsTrouble(e))
            {
                throw;
            }

            ct.ThrowIfCancellationRequested();
            throw hostKeyError ?? Failed(e);
        }
    }
}
