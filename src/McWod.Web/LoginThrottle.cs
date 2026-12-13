namespace McWod.Web;

/// <summary>
/// Tracks wrong passwords per client IP: a few are free, then the wait doubles, with no hard lock.
/// </summary>
/// <param name="time">The clock, replaced by a fake one in tests.</param>
internal sealed class LoginThrottle(TimeProvider time)
{
    private const int FreeTries = 3;
    private static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(5);

    // shortcut: entries only go on success, fine for a LAN with a handful of IPs
    private readonly Dictionary<string, (int Fails, DateTimeOffset Until)> _byIp = [];
    private readonly HashSet<string> _checking = [];
    private readonly Lock _lock = new();

    /// <summary>
    /// Takes the IP's one running try, so parallel tries cannot slip past the count or fill the queue.
    /// </summary>
    /// <param name="ip">The client IP address.</param>
    /// <returns>
    /// True when the IP's try was taken; false when one is still being checked, and after a true the caller must call Leave once the try was counted.
    /// </returns>
    public bool Enter(string ip)
    {
        lock (_lock)
        {
            return _checking.Add(ip);
        }
    }

    /// <summary>
    /// Marks the try as counted so the next one may come.
    /// </summary>
    /// <param name="ip">The client IP address.</param>
    public void Leave(string ip)
    {
        lock (_lock)
        {
            _checking.Remove(ip);
        }
    }

    /// <summary>
    /// Returns how long this IP has to wait before the next try.
    /// </summary>
    /// <param name="ip">The client IP address.</param>
    /// <returns>
    /// The time the IP has to wait before the next try; zero when it may try now.
    /// </returns>
    public TimeSpan Wait(string ip)
    {
        var now = time.GetUtcNow();
        lock (_lock)
        {
            return _byIp.TryGetValue(ip, out var e) && e.Until > now ? e.Until - now : TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Records a wrong password for this IP.
    /// </summary>
    /// <param name="ip">The client IP address.</param>
    public void Failed(string ip)
    {
        lock (_lock)
        {
            var fails = _byIp.GetValueOrDefault(ip).Fails + 1;
            var wait = fails <= FreeTries ? TimeSpan.Zero : TimeSpan.FromSeconds(Math.Min(Math.Pow(2, fails - FreeTries), MaxWait.TotalSeconds));
            _byIp[ip] = (fails, time.GetUtcNow() + wait);
        }
    }

    /// <summary>
    /// Records a right password and starts the count over.
    /// </summary>
    /// <param name="ip">The client IP address.</param>
    public void Succeeded(string ip)
    {
        lock (_lock)
        {
            _byIp.Remove(ip);
        }
    }
}
