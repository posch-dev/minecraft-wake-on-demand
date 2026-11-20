using McWod.Core;
using McWod.Remote.Ssh;
using Microsoft.Extensions.Logging;

namespace McWod.Remote.Backend;

/// <summary>
/// Runs server commands through the wrapper script on the server PC over SSH. It sends only bare words such as start, stop, status, rcon and suspend, and the forced command of the SSH key runs the wrapper with them.
/// </summary>
public sealed partial class DockerBackend : IServerBackend
{
    // itzg saves on SIGTERM, a big world takes longer than a normal command; the wrapper waits up to 300 s (compose STOP_DURATION 290 stays under it)
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(360);

    // the first start of a version downloads its image, over 1 GB
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(30);
    private readonly ISshRunner _ssh;
    private readonly TimeSpan _timeout;
    private readonly ILogger? _log;

    /// <summary>
    /// Initializes a new instance of the <see cref="DockerBackend"/> class. Takes the SSH runner and an optional timeout for commands.
    /// </summary>
    /// <param name="ssh">The SSH runner; tests pass a fake.</param>
    /// <param name="timeout">The time limit per command, or null for the default of 60 seconds, which leaves room for stop to save the world.</param>
    /// <param name="log">The logger that warns when a stop had to kill the server, or null for none.</param>
    public DockerBackend(ISshRunner ssh, TimeSpan? timeout = null, ILogger? log = null)
    {
        _ssh = ssh;
        _log = log;
        _timeout = timeout ?? TimeSpan.FromSeconds(60);
    }

    /// <inheritdoc/>
    public async Task StartAsync(CancellationToken ct = default) => await RunAsync("start", ct, StartTimeout).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task StopAsync(CancellationToken ct = default)
    {
        var output = await RunAsync("stop", ct, StopTimeout).ConfigureAwait(false);
        if (_log is not null && output.Split('\n').Any(l => l.Trim() == "killed"))
        {
            LogKilled(_log);
        }
    }

    /// <inheritdoc/>
    public async Task<string> LogTailAsync(CancellationToken ct = default) => await RunAsync("start-log", ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task SuspendAsync(CancellationToken ct = default) => await RunAsync("suspend", ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<ServerStatus> StatusAsync(CancellationToken ct = default)
    {
        var output = await RunAsync("status", ct).ConfigureAwait(false);
        return output switch
        {
            "running" => ServerStatus.Running,
            "stopped" => ServerStatus.Stopped,
            _ => throw new BackendException($"status gave unexpected answer \"{output}\""),
        };
    }

    /// <inheritdoc/>
    public async Task<string> RconAsync(string command, CancellationToken ct = default)
    {
        // one line only, the wrapper is the 2nd guard
        if (string.IsNullOrWhiteSpace(command) || command.Any(char.IsControl))
        {
            throw new BackendException("rcon command must be one non-empty line");
        }

        return await RunAsync("rcon " + command.Trim(), ct).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Minecraft did not stop in time and was killed, the last save may be missing")]
    private static partial void LogKilled(ILogger logger);

    private async Task<string> RunAsync(string command, CancellationToken ct, TimeSpan? timeout = null)
    {
        SshResult r;
        try
        {
            r = await _ssh.RunAsync(command, timeout ?? _timeout, ct).ConfigureAwait(false);
        }
        catch (SshFailedException e)
        {
            throw new BackendException(e.Message, e);
        }

        return r.ExitCode == 0
            ? r.Output
            : throw new BackendException($"\"{command.Split(' ')[0]}\" failed (exit {r.ExitCode}): {r.Output}");
    }
}
