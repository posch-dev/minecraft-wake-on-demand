using System.Diagnostics.CodeAnalysis;

namespace McWod.Power.Server;

/// <summary>
/// Lets one wake or stop run at a time and tracks whether a manual stop waits for its turn.
/// </summary>
[SuppressMessage("Reliability", "CA1001", Justification = "SemaphoreSlim w/o wait handle, nothing to dispose")]
internal sealed class OpGate
{
    private readonly SemaphoreSlim _op = new(1, 1);
    private int _stopsAsked; // a start stops waiting when a manual stop waits

    /// <summary>
    /// Gets a value indicating whether a manual stop waits for its turn.
    /// </summary>
    public bool StopAsked => Volatile.Read(ref _stopsAsked) > 0;

    /// <summary>
    /// Waits until no other wake or stop holds the gate.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task that completes once the caller holds the gate.
    /// </returns>
    public Task WaitAsync(CancellationToken ct = default) => _op.WaitAsync(ct);

    /// <summary>
    /// Takes the gate only if it is free right now.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with true when the caller now holds the gate; otherwise, false.
    /// </returns>
    public Task<bool> TryEnterAsync(CancellationToken ct) => _op.WaitAsync(0, ct);

    /// <summary>
    /// Releases the gate for the next waiter.
    /// </summary>
    public void Release() => _op.Release();

    /// <summary>
    /// Waits for the gate as a stop; a manual one counts in <see cref="StopAsked"/> while it waits.
    /// </summary>
    /// <param name="manual">True for a manual stop, which makes a running start give way.</param>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task that completes once the caller holds the gate.
    /// </returns>
    public async Task WaitAsStopAsync(bool manual, CancellationToken ct)
    {
        var n = manual ? 1 : 0;
        Interlocked.Add(ref _stopsAsked, n);
        try
        {
            await _op.WaitAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Add(ref _stopsAsked, -n);
        }
    }
}
