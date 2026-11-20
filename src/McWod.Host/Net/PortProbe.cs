using System.Net;
using System.Net.Sockets;

namespace McWod.Host.Net;

/// <summary>
/// TCP port check, doubles as "is host up" (no ICMP, needs root or ping binary).
/// </summary>
public static class PortProbe
{
    /// <summary>
    /// True when nothing listens on the TCP port (bind test, all addresses).
    /// </summary>
    /// <param name="port">The number of the TCP port to check.</param>
    /// <returns>
    /// True when nothing listens on the port; otherwise, false.
    /// </returns>
    public static bool IsFree(int port)
    {
        var l = new TcpListener(IPAddress.Any, port);
        try
        {
            l.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        finally
        {
            l.Stop();
        }
    }

    /// <summary>
    /// True when connect works within the timeout.
    /// </summary>
    /// <param name="host">The IP address or host name to connect to.</param>
    /// <param name="port">The number of the TCP port to connect to.</param>
    /// <param name="timeout">The maximum time to wait for the connection.</param>
    /// <param name="ct">A token to cancel the check, which makes the method throw.</param>
    /// <returns>
    /// A task with true when the connection succeeds within the timeout; otherwise, false.
    /// </returns>
    public static async Task<bool> IsOpenAsync(string host, int port, TimeSpan timeout, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        using var tcp = new TcpClient();
        try
        {
            await tcp.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false; // timeout
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
