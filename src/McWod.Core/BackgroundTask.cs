using Microsoft.Extensions.Logging;

namespace McWod.Core;

/// <summary>
/// Keeps a background loop from dying silently.
/// </summary>
public static partial class BackgroundTask
{
    /// <summary>
    /// Runs it, logs anything unexpected (Error) instead of losing it.
    /// </summary>
    /// <param name="name">The name shown in the log.</param>
    /// <param name="run">The loop to run.</param>
    /// <param name="log">The logger that receives the messages.</param>
    /// <returns>
    /// A task that completes when the loop ends and never throws, even when canceled.
    /// </returns>
    public static async Task RunAsync(string name, Func<Task> run, ILogger log)
    {
        try
        {
            await run().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // shutdown
        }
        catch (Exception e)
        {
            LogCrashed(log, name, e.GetType().Name, e.Message);
        }
    }

    /// <summary>
    /// Polls now, then every period, until cancelled.
    /// </summary>
    /// <param name="period">The time between two polls.</param>
    /// <param name="time">The clock used for waiting, replaced by a fake in tests.</param>
    /// <param name="poll">The poll that runs once per period.</param>
    /// <param name="ct">The token that stops the loop when canceled.</param>
    /// <returns>
    /// A task that completes when the token is canceled.
    /// </returns>
    public static async Task EveryAsync(TimeSpan period, TimeProvider time, Func<Task> poll, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(period, time);
        try
        {
            do
            {
                await poll().ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            // shutdown
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Background task {Name} died: {Type}: {Reason}")]
    private static partial void LogCrashed(ILogger logger, string name, string type, string reason);
}
