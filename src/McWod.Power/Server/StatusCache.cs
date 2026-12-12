namespace McWod.Power.Server;

/// <summary>
/// Holds the last real status JSON, so a ping storm costs the server only one ping every few seconds.
/// </summary>
public sealed class StatusCache
{
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(5);
    private readonly IServerNetwork _net;
    private readonly TimeProvider _time;
    private readonly object _lock = new();
    private Task<string?>? _fetch;
    private DateTimeOffset _at;

    /// <summary>
    /// Initializes a new instance of the <see cref="StatusCache"/> class.
    /// </summary>
    /// <param name="net">The network access that fetches the raw status JSON.</param>
    /// <param name="time">The clock, replaced by a fake in tests.</param>
    public StatusCache(IServerNetwork net, TimeProvider time)
    {
        _net = net;
        _time = time;
    }

    /// <summary>
    /// Returns the cached JSON, fetching it again after 5 seconds, and pings in flight share one fetch.
    /// </summary>
    /// <param name="ct">The token that aborts only this caller's wait, not the shared fetch.</param>
    /// <returns>
    /// A task with the raw status JSON, or null when the server gave no answer (not cached).
    /// </returns>
    public async Task<string?> GetAsync(CancellationToken ct = default)
    {
        Task<string?> fetch;
        lock (_lock)
        {
            if (_fetch is null || (_fetch.IsCompleted && _time.GetUtcNow() - _at >= Ttl))
            {
                _fetch = _net.FetchStatusJsonAsync(CancellationToken.None);
                _at = _time.GetUtcNow();
            }

            fetch = _fetch;
        }

        var json = await fetch.WaitAsync(ct).ConfigureAwait(false);
        if (json is null)
        {
            lock (_lock)
            {
                _fetch = ReferenceEquals(_fetch, fetch) ? null : _fetch;
            }
        }

        return json;
    }
}
