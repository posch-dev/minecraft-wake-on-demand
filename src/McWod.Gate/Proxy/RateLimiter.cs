using System.Net;

namespace McWod.Gate.Proxy;

/// <summary>
/// Counts connections per client IP in a fixed one minute window, IPv4-mapped addresses count as IPv4.
/// </summary>
public sealed class RateLimiter
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly TimeProvider _time;
    private readonly Dictionary<IPAddress, (DateTimeOffset Start, int Count)> _hits = new();
    private readonly Lock _lock = new();
    private DateTimeOffset _lastSweep;

    /// <summary>
    /// Initializes a new instance of the <see cref="RateLimiter"/> class.
    /// </summary>
    /// <param name="time">Clock that decides when a window has ended, fake in tests.</param>
    public RateLimiter(TimeProvider time)
    {
        _time = time;
        _lastSweep = time.GetUtcNow();
    }

    /// <summary>
    /// Gets the number of IPs currently tracked, for tests.
    /// </summary>
    internal int Tracked
    {
        get
        {
            lock (_lock)
            {
                return _hits.Count;
            }
        }
    }

    /// <summary>
    /// Counts one connection from this IP and starts a new window when the old one has ended.
    /// </summary>
    /// <param name="ip">Client IP, IPv4-mapped IPv6 is treated as IPv4.</param>
    /// <returns>
    /// The number of connections from this IP in the current window, this one included.
    /// </returns>
    public int Hit(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        var now = _time.GetUtcNow();
        lock (_lock)
        {
            // drop old IPs once per window, so scanners can't grow the map forever
            if (now - _lastSweep >= Window)
            {
                foreach (var old in _hits.Where(h => now - h.Value.Start >= Window).Select(h => h.Key).ToList())
                {
                    _hits.Remove(old);
                }

                _lastSweep = now;
            }

            var e = _hits.TryGetValue(ip, out var h) && now - h.Start < Window ? (h.Start, h.Count + 1) : (now, 1);
            _hits[ip] = e;
            return e.Item2;
        }
    }
}
