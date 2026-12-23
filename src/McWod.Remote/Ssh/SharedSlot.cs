namespace McWod.Remote.Ssh;

/// <summary>
/// One connection of <see cref="SharedConnection{T}"/> and who uses it.
/// </summary>
/// <typeparam name="T">The type of the connection.</typeparam>
/// <param name="opening">The task that opens the connection.</param>
internal sealed class SharedSlot<T>(Task<T> opening)
    where T : class, IDisposable
{
    /// <summary>
    /// Gets the task that opens the connection.
    /// </summary>
    public Task<T> Opening { get; } = opening;

    /// <summary>
    /// Gets or sets how many commands use it right now.
    /// </summary>
    public int Users { get; set; }

    /// <summary>
    /// Gets or sets the timer that closes it after a quiet while.
    /// </summary>
    public ITimer? Quiet { get; set; }

    /// <summary>
    /// Closes the connection in the background, also when it is still opening.
    /// </summary>
    public void Close()
    {
        Quiet?.Dispose();
        _ = Opening.ContinueWith(t => t.Result.Dispose(), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
    }
}
