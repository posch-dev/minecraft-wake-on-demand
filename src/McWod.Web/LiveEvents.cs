using System.Threading.Channels;

namespace McWod.Web;

/// <summary>
/// Fans out to the open /api/events streams; a slow reader loses its oldest frames.
/// </summary>
internal sealed class LiveEvents
{
    private readonly List<Channel<string>> _clients = [];

    /// <summary>
    /// Gets the number of open streams.
    /// </summary>
    public int Count
    {
        get
        {
            lock (_clients)
            {
                return _clients.Count;
            }
        }
    }

    /// <summary>
    /// Builds the SSE text for one event.
    /// </summary>
    /// <param name="name">The SSE event name.</param>
    /// <param name="json">The event data as a single line.</param>
    /// <returns>
    /// The frame text, including the closing blank line.
    /// </returns>
    public static string Frame(string name, string json) => $"event: {name}\ndata: {json}\n\n";

    /// <summary>
    /// Opens a stream.
    /// </summary>
    /// <param name="first">The frame the stream starts with, or null when it starts empty.</param>
    /// <returns>
    /// A channel with ready SSE frames; the caller hands it back to Leave.
    /// </returns>
    public Channel<string> Join(string? first)
    {
        var ch = Channel.CreateBounded<string>(new BoundedChannelOptions(128) { FullMode = BoundedChannelFullMode.DropOldest });
        if (first is not null)
        {
            ch.Writer.TryWrite(first);
        }

        lock (_clients)
        {
            _clients.Add(ch);
        }

        return ch;
    }

    /// <summary>
    /// Closes a stream.
    /// </summary>
    /// <param name="ch">The channel returned by Join.</param>
    public void Leave(Channel<string> ch)
    {
        lock (_clients)
        {
            _clients.Remove(ch);
        }
    }

    /// <summary>
    /// Sends one frame to every open stream.
    /// </summary>
    /// <param name="name">The SSE event name.</param>
    /// <param name="json">The event data as a single line.</param>
    public void Publish(string name, string json)
    {
        var frame = Frame(name, json);
        lock (_clients)
        {
            foreach (var ch in _clients)
            {
                ch.Writer.TryWrite(frame);
            }
        }
    }
}
