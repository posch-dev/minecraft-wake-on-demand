using System.Net.Sockets;
using System.Text.Json;

namespace McWod.App.Control;

/// <summary>
/// Talks to the running McWOD over its control socket with one request and one reply.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static class ControlClient
{
    /// <summary>
    /// Sends a command and waits for the reply line.
    /// </summary>
    /// <param name="socketPath">The path of the control socket file.</param>
    /// <param name="cmd">The command to send: status, wake, stop or sleep.</param>
    /// <param name="timeout">The maximum time for connecting and receiving the reply; wake waits for the boot.</param>
    /// <param name="ct">A token that cancels the operation.</param>
    /// <returns>
    /// A task with the reply of the service.
    /// </returns>
    /// <exception cref="IOException">Thrown when there is no socket, nobody is listening, the timeout elapses or the reply is garbage.</exception>
    public static Task<ControlResponse> SendAsync(string socketPath, string cmd, TimeSpan timeout, CancellationToken ct = default) =>
        SendAsync(socketPath, new ControlRequest { Cmd = cmd }, timeout, ct);

    /// <summary>
    /// Sends a request with arguments and waits for the reply line.
    /// </summary>
    /// <param name="socketPath">The path of the control socket file.</param>
    /// <param name="request">The request with the command and its arguments.</param>
    /// <param name="timeout">The maximum time for connecting and receiving the reply.</param>
    /// <param name="ct">A token that cancels the operation.</param>
    /// <returns>
    /// A task with the reply of the service.
    /// </returns>
    /// <exception cref="IOException">Thrown when there is no socket, nobody is listening, the timeout elapses or the reply is garbage.</exception>
    public static async Task<ControlResponse> SendAsync(string socketPath, ControlRequest request, TimeSpan timeout, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        using var sock = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await sock.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cts.Token).ConfigureAwait(false);
            using var stream = new NetworkStream(sock);
            using var reader = new StreamReader(stream);
            await using var writer = new StreamWriter(stream) { AutoFlush = true, NewLine = "\n" };
            await writer.WriteLineAsync(JsonSerializer.Serialize(request, ControlJsonContext.Default.ControlRequest)).ConfigureAwait(false);
            var line = await reader.ReadLineAsync(cts.Token).ConfigureAwait(false);
            return line is null ? throw new IOException("McWOD closed the connection") : JsonSerializer.Deserialize(line, ControlJsonContext.Default.ControlResponse) ?? throw new IOException("empty reply");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new IOException($"no reply from {socketPath} in {timeout.TotalSeconds:0}s");
        }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.AccessDenied)
        {
            throw new IOException($"no access to {socketPath}, try it with sudo", e);
        }
        catch (Exception e) when (e is SocketException or JsonException or ArgumentOutOfRangeException)
        {
            throw new IOException($"cannot talk to {socketPath}: {e.Message}", e);
        }
    }
}
