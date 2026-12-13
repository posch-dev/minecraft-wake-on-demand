using System.Threading.Channels;

namespace McWod.App.Control;

/// <summary>
/// Fans control events out to every subscriber, socket or web.
/// </summary>
internal sealed class EventFeed
{
    private readonly List<Channel<ControlEvent>> _subs = [];

    /// <summary>
    /// Streams the same events as subscribe in-process, for the web, and starts listening on the first read.
    /// </summary>
    /// <param name="ct">A token that ends the subscription when cancelled.</param>
    /// <returns>
    /// The events, until the token is cancelled.
    /// </returns>
    internal async IAsyncEnumerable<ControlEvent> EventsAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var ch = Join();
        try
        {
            await foreach (var ev in ch.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                yield return ev;
            }
        }
        finally
        {
            Leave(ch);
        }
    }

    /// <summary>
    /// Hands the event to every subscriber.
    /// </summary>
    /// <param name="ev">The event to publish to all subscribers.</param>
    internal void Publish(ControlEvent ev)
    {
        lock (_subs)
        {
            foreach (var ch in _subs)
            {
                ch.Writer.TryWrite(ev);
            }
        }
    }

    // drop oldest if a client reads too slow
    private Channel<ControlEvent> Join()
    {
        var ch = Channel.CreateBounded<ControlEvent>(new BoundedChannelOptions(256) { FullMode = BoundedChannelFullMode.DropOldest });
        lock (_subs)
        {
            _subs.Add(ch);
        }

        return ch;
    }

    private void Leave(Channel<ControlEvent> ch)
    {
        lock (_subs)
        {
            _subs.Remove(ch);
        }
    }
}
