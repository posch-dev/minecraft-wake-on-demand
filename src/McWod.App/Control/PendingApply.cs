using McWod.Core;
using McWod.Power.Server;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging;

namespace McWod.App.Control;

/// <summary>
/// Applies the settings that were saved while the server was asleep once it is online. It is partial for the logger source generator.
/// </summary>
/// <param name="server">The server instance.</param>
/// <param name="admin">The wrapper admin.</param>
/// <param name="log">The logger.</param>
internal sealed partial class PendingApply(ServerInstance server, ServerAdmin admin, ILogger log)
{
    /// <summary>
    /// Gets or sets the time to wait between two attempts.
    /// </summary>
    internal TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Tries three times, because rcon may need a moment, and stops the server if the whitelist or bans stay unset.
    /// </summary>
    /// <returns>
    /// A task that completes when the pending changes are applied.
    /// </returns>
    internal async Task RunAsync()
    {
        for (var i = 0; i < 3; i++)
        {
            try
            {
                await admin.ApplyPendingAsync(server.Version?.Name).ConfigureAwait(false);
                return;
            }
            catch (BackendException e)
            {
                LogPending(log, e.Message);
                await Task.Delay(RetryDelay).ConfigureAwait(false);
            }
        }

        // better off than open for someone who is banned
        if (admin.Lists.Unsafe)
        {
            LogUnsafe(log);
            await server.StopAsync().ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Saved gamerules not set yet: {Reason}")]
    private static partial void LogPending(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Whitelist or bans could not be set, stopping the server")]
    private static partial void LogUnsafe(ILogger logger);
}
