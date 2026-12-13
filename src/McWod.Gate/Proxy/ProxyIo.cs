using System.Net.Sockets;

namespace McWod.Gate.Proxy;

/// <summary>
/// Provides timeouts, log-safe client text and the polite close shared by the connection steps.
/// </summary>
internal static class ProxyIo
{
    /// <summary>
    /// Upper bound for each read, write and dial of a connection step.
    /// </summary>
    internal static readonly TimeSpan IoTimeout = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Creates a token source that fires on shutdown or after the io timeout, whichever comes first.
    /// </summary>
    /// <param name="ct">Shutdown token the new source is linked to.</param>
    /// <returns>
    /// The linked source, which the caller disposes.
    /// </returns>
    internal static CancellationTokenSource Timeout(CancellationToken ct)
    {
        var t = CancellationTokenSource.CreateLinkedTokenSource(ct);
        t.CancelAfter(IoTimeout);
        return t;
    }

    /// <summary>
    /// Makes client supplied text safe for the log so it cannot fake log lines.
    /// </summary>
    /// <param name="s">Raw text from the client, such as a name or hostname.</param>
    /// <returns>
    /// The text cut to at most 64 characters with control characters replaced by "?".
    /// </returns>
    internal static string Clean(string s) => string.Concat(s.Take(64).Select(ch => char.IsControl(ch) ? '?' : ch));

    /// <summary>
    /// Sends FIN and reads until the peer closes, waiting only briefly. Closing with unread bytes sends RST and the client may lose our last packet.
    /// </summary>
    /// <param name="client">Client stream to close down, its socket is not disposed here.</param>
    /// <param name="ct">Shutdown token.</param>
    /// <returns>
    /// A task that completes when the peer closed or the wait ran out.
    /// </returns>
    internal static async Task DrainAsync(NetworkStream client, CancellationToken ct)
    {
        try
        {
            client.Socket.Shutdown(SocketShutdown.Send);
            using var t = CancellationTokenSource.CreateLinkedTokenSource(ct);
            t.CancelAfter(DrainTimeout);
            var sink = new byte[512];
            while (await client.ReadAsync(sink, t.Token).ConfigureAwait(false) > 0)
            {
            }
        }
        catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
            // peer reset or too slow, we are closing anyway
        }
    }
}
