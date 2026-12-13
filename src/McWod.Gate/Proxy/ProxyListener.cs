using System.Collections.Concurrent;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;

namespace McWod.Gate.Proxy;

/// <summary>
/// Accept loop for the proxy port, one task per connection. One failing connection never stops it.
/// </summary>
public sealed partial class ProxyListener
{
    private readonly ConnectionHandler _handler;
    private readonly ILogger<ProxyListener> _log;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProxyListener"/> class.
    /// </summary>
    /// <param name="handler">Handles each accepted connection.</param>
    /// <param name="log">Logger for failed accepts and connection errors.</param>
    public ProxyListener(ConnectionHandler handler, ILogger<ProxyListener> log)
    {
        _handler = handler;
        _log = log;
    }

    /// <summary>
    /// Accepts connections until <paramref name="ct"/> fires, then waits for open connections to close.
    /// </summary>
    /// <param name="listener">Already started TCP listener, the caller stops and disposes it.</param>
    /// <param name="ct">Shutdown token, stops accepting and also ends open connections.</param>
    /// <returns>
    /// A task that completes when all open connections are gone.
    /// </returns>
    public async Task RunAsync(TcpListener listener, CancellationToken ct)
    {
        var open = new ConcurrentDictionary<Task, bool>();
        while (true)
        {
            Socket client;
            try
            {
                client = await listener.AcceptSocketAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException e)
            {
                LogAcceptFailed(_log, e.Message);
                continue;
            }

            var t = Task.Run(() => HandleAsync(client, ct), CancellationToken.None);
            open.TryAdd(t, true);
            _ = t.ContinueWith(done => open.TryRemove(done, out _), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }

        await Task.WhenAll(open.Keys).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "accept failed: {Error}")]
    private static partial void LogAcceptFailed(ILogger logger, string error);

    [LoggerMessage(Level = LogLevel.Debug, Message = "connection {Remote} ended: {Error}")]
    private static partial void LogConnectionError(ILogger logger, string remote, string error);

    private async Task HandleAsync(Socket client, CancellationToken ct)
    {
        var remote = client.RemoteEndPoint?.ToString() ?? "?";
        try
        {
            await _handler.HandleAsync(client, ct).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // one bad connection must not kill the listener
        catch (Exception e)
#pragma warning restore CA1031
        {
            LogConnectionError(_log, remote, e.Message);
        }
        finally
        {
            client.Dispose();
        }
    }
}
