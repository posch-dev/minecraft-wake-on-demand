using McWod.Core.Config;

namespace McWod.Power.Server;

/// <summary>
/// Applies a cooldown after a boot and a backoff after failed wakes.
/// </summary>
internal sealed class WakeBackoff
{
    private readonly ServerConfig _cfg;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private DateTimeOffset? _lastAttempt;
    private int _failures;

    /// <summary>
    /// Initializes a new instance of the <see cref="WakeBackoff"/> class with no attempt yet.
    /// </summary>
    /// <param name="cfg">The server config, for the cooldown and backoff timeouts.</param>
    /// <param name="time">The time source for timestamps and deadlines.</param>
    public WakeBackoff(ServerConfig cfg, TimeProvider time)
    {
        _cfg = cfg;
        _time = time;
    }

    /// <summary>
    /// Gets the number of failed wakes in a row. It resets after a successful boot.
    /// </summary>
    public int Failures
    {
        get
        {
            lock (_lock)
            {
                return _failures;
            }
        }
    }

    /// <summary>
    /// Gets the time until the next wake is allowed, zero = no cooldown or backoff running.
    /// </summary>
    public TimeSpan Remaining
    {
        get
        {
            lock (_lock)
            {
                if (_lastAttempt is not { } last)
                {
                    return TimeSpan.Zero;
                }

                var t = _cfg.Timeouts;

                // Pow instead of shift, huge counts just hit the cap
                var delay = _failures == 0
                    ? TimeSpan.FromSeconds(t.BootCooldown)
                    : TimeSpan.FromSeconds(Math.Min(t.BootFailureBackoff * Math.Pow(2, _failures - 1), t.BootMaxBackoff));
                var left = last + delay - _time.GetUtcNow();
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
        }
    }

    /// <summary>
    /// Records that a boot attempt starts now.
    /// </summary>
    /// <param name="now">The time the attempt began; the cooldown counts from it.</param>
    public void Attempt(DateTimeOffset now)
    {
        lock (_lock)
        {
            _lastAttempt = now;
        }
    }

    /// <summary>
    /// Drops the last attempt so that it does not count and no cooldown applies.
    /// </summary>
    public void Forget()
    {
        lock (_lock)
        {
            _lastAttempt = null;
        }
    }

    /// <summary>
    /// A boot worked: resets the failure count.
    /// </summary>
    public void Succeeded()
    {
        lock (_lock)
        {
            _failures = 0;
        }
    }

    /// <summary>
    /// Records that a boot failed, and the backoff counts from now.
    /// </summary>
    /// <returns>
    /// The number of failed wakes in a row.
    /// </returns>
    public int Failed()
    {
        lock (_lock)
        {
            // the backoff counts from the failure, not from the start of a try that took minutes
            _lastAttempt = _time.GetUtcNow();
            return ++_failures;
        }
    }
}
