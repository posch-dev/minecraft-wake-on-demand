namespace McWod.Remote.Ssh;

/// <summary>
/// One connection for all short commands, a login per command is slow. Closes after a quiet while.
/// </summary>
/// <typeparam name="T">The type of the connection.</typeparam>
/// <param name="open">Opens a connection within the given time, or throws.</param>
/// <param name="alive">Checks whether a connection is still usable.</param>
/// <param name="time">The clock for the quiet while.</param>
internal sealed class SharedConnection<T>(Func<TimeSpan, T> open, Func<T, bool> alive, TimeProvider time)
    where T : class, IDisposable
{
    /// <summary>
    /// Commands at once per connection, sshd allows 10 (MaxSessions).
    /// </summary>
    internal const int MaxUsers = 8;

    /// <summary>
    /// Quiet time until the connection closes, shorter than any reboot so a dead one is never reused.
    /// </summary>
    internal static readonly TimeSpan Idle = TimeSpan.FromSeconds(20);

    private readonly Lock _lock = new();
    private SharedSlot<T>? _slot;

    /// <summary>
    /// Runs something on the shared connection and opens it first when needed. A failure closes it for later callers.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="wait">The longest wait for the connection.</param>
    /// <param name="body">What to run on the connection.</param>
    /// <param name="ct">The token that cancels the wait; the connection stays for the others.</param>
    /// <returns>
    /// A task with the result of the body.
    /// </returns>
    /// <exception cref="TimeoutException">Thrown when the connection is not open in time.</exception>
    public async Task<TResult> UseAsync<TResult>(TimeSpan wait, Func<T, Task<TResult>> body, CancellationToken ct)
    {
        var slot = Take(wait);
        try
        {
            return await body(await slot.Opening.WaitAsync(wait, ct).ConfigureAwait(false)).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Drop(slot);
            throw;
        }
        finally
        {
            Release(slot);
        }
    }

    /// <summary>
    /// Makes the next caller open a new connection; running commands finish on the old one.
    /// </summary>
    public void Drop() => Drop(null);

    private SharedSlot<T> Take(TimeSpan wait)
    {
        lock (_lock)
        {
            if (_slot is { } old && (old.Users >= MaxUsers || (old.Opening.IsCompleted && !(old.Opening.IsCompletedSuccessfully && alive(old.Opening.Result)))))
            {
                Forget(old);
            }

            if (_slot is null)
            {
                var slot = new SharedSlot<T>(Task.Run(() => open(wait)));
                slot.Quiet = time.CreateTimer(_ => Expire(slot), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                _slot = slot;
            }

            _slot.Users++;
            return _slot;
        }
    }

    private void Release(SharedSlot<T> slot)
    {
        lock (_lock)
        {
            if (--slot.Users > 0)
            {
                return;
            }

            if (slot == _slot)
            {
                slot.Quiet?.Change(Idle, Timeout.InfiniteTimeSpan);
            }
            else
            {
                slot.Close();
            }
        }
    }

    private void Expire(SharedSlot<T> slot)
    {
        lock (_lock)
        {
            if (slot == _slot && slot.Users == 0)
            {
                Forget(slot);
            }
        }
    }

    // null = whatever is shared now
    private void Drop(SharedSlot<T>? slot)
    {
        lock (_lock)
        {
            if (_slot is { } now && (slot is null || slot == now))
            {
                Forget(now);
            }
        }
    }

    // under the lock; with users left the last one closes it
    private void Forget(SharedSlot<T> slot)
    {
        _slot = null;
        if (slot.Users == 0)
        {
            slot.Close();
        }
    }
}
