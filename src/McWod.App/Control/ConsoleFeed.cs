using System.Threading.Channels;
using McWod.Core;
using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Provides the server console tail as control events.
/// </summary>
/// <param name="admin">The wrapper admin, used to read the console.</param>
internal sealed class ConsoleFeed(ServerAdmin admin)
{
    /// <summary>
    /// Streams the console tail as events for socket and web: the last 200 lines, then live. It starts on the first read.
    /// </summary>
    /// <param name="ct">A token that ends the subscription when cancelled.</param>
    /// <returns>
    /// The console lines, followed by console_end when the tail stops by itself.
    /// </returns>
    internal async IAsyncEnumerable<ControlEvent> ConsoleEventsAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var ch = Channel.CreateBounded<string>(new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest });
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        string? why = null;
        var tail = Task.Run(
            async () =>
            {
                try
                {
                    await admin.ConsoleAsync(l => ch.Writer.TryWrite(l), cts.Token).ConfigureAwait(false);
                }
                catch (BackendException e)
                {
                    why = e.Message;
                }
                catch (OperationCanceledException)
                {
                    // client left
                }
                finally
                {
                    ch.Writer.TryComplete();
                }
            },
            CancellationToken.None);
        try
        {
            await foreach (var l in ch.Reader.ReadAllAsync(cts.Token).ConfigureAwait(false))
            {
                yield return new ControlEvent { Event = "console", Line = l };
            }

            yield return new ControlEvent { Event = "console_end", Line = why ?? "console ended" };
        }
        finally
        {
            await cts.CancelAsync().ConfigureAwait(false);
            await tail.ConfigureAwait(false);
        }
    }
}
