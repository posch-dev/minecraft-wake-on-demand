using Microsoft.Extensions.Logging;

namespace McWod.Core;

/// <summary>
/// A download nobody waits for: one at a time, after a failed one a pause.
/// </summary>
/// <param name="name">The name shown in the log.</param>
/// <param name="load">The download to run; it returns false when it failed.</param>
/// <param name="retry">The pause between two tries.</param>
/// <param name="log">The logger that receives the messages.</param>
public sealed class BackgroundLoad(string name, Func<Task<bool>> load, TimeSpan retry, ILogger log)
{
    private readonly Lock _gate = new();
    private bool _busy;
    private long _nextTry;

    /// <summary>
    /// Raised once the background download has finished and its result can be used.
    /// </summary>
    public event Action? Loaded;

    /// <summary>
    /// Starts it, does nothing while it runs or in the pause.
    /// </summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_busy || Environment.TickCount64 < _nextTry)
            {
                return;
            }

            (_busy, _nextTry) = (true, Environment.TickCount64 + (long)retry.TotalMilliseconds);
        }

        _ = BackgroundTask.RunAsync(name, RunAsync, log);
    }

    private async Task RunAsync()
    {
        try
        {
            if (await load().ConfigureAwait(false))
            {
                Loaded?.Invoke();
            }
        }
        finally
        {
            lock (_gate)
            {
                _busy = false;
            }
        }
    }
}
