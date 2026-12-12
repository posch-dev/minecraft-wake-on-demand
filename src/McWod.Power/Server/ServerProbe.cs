using McWod.Core;
using McWod.Core.Config;
using McWod.Remote.Backend;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Server;

/// <summary>
/// Looks at the PC and the container to find out whether they are off, gone or why they exited. It polls until something holds.
/// </summary>
internal sealed class ServerProbe
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    private readonly ServerConfig _cfg;
    private readonly IServerBackend _backend;
    private readonly IServerNetwork _net;
    private readonly TimeProvider _time;
    private readonly ILogger _log;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerProbe"/> class.
    /// </summary>
    /// <param name="cfg">The server config, used only for its name in log messages.</param>
    /// <param name="backend">The backend for container status, log and stop.</param>
    /// <param name="net">The network access that probes the PC.</param>
    /// <param name="time">The time source for timestamps and deadlines.</param>
    /// <param name="log">The logger for this part's state and failure messages.</param>
    public ServerProbe(ServerConfig cfg, IServerBackend backend, IServerNetwork net, TimeProvider time, ILogger log)
    {
        _cfg = cfg;
        _backend = backend;
        _net = net;
        _time = time;
        _log = log;
    }

    /// <summary>
    /// Waits for the pause between two looks.
    /// </summary>
    /// <returns>
    /// A task that completes after one poll interval.
    /// </returns>
    public Task PauseAsync() => Task.Delay(PollInterval, _time);

    /// <summary>
    /// Checks whether the PC is off or its container gone; a missing ping alone is not off, the server may still save, boot or hang.
    /// </summary>
    /// <returns>
    /// A task with true when the PC is off; otherwise, false.
    /// </returns>
    public async Task<bool> OffAsync() =>
        !await _net.IsHostUpAsync().ConfigureAwait(false) || await ContainerGoneAsync().ConfigureAwait(false);

    /// <summary>
    /// Checks whether the container has stopped, and an unclear answer such as an ssh hiccup counts as still running.
    /// </summary>
    /// <returns>
    /// A task with true when the container is gone; otherwise, false.
    /// </returns>
    public async Task<bool> ContainerGoneAsync()
    {
        try
        {
            return await _backend.StatusAsync().ConfigureAwait(false) == ServerStatus.Stopped;
        }
        catch (BackendException)
        {
            return false;
        }
    }

    /// <summary>
    /// Reads why the container exited from the end of its log.
    /// </summary>
    /// <returns>
    /// A task with the text for the wake_failed webhook: the tail of the container log, or a plain note when the log is unreadable.
    /// </returns>
    public async Task<string> ExitReasonAsync()
    {
        try
        {
            var tail = (await _backend.LogTailAsync().ConfigureAwait(false)).Trim().ReplaceLineEndings(" | ");
            return tail.Length > 0 ? "container exited: " + tail[^Math.Min(tail.Length, 300)..] : "container exited";
        }
        catch (BackendException)
        {
            return "container exited";
        }
    }

    /// <summary>
    /// Stops the container, and a failure is only logged.
    /// </summary>
    /// <returns>
    /// A task that completes after the stop, even when it failed.
    /// </returns>
    public async Task StopQuietlyAsync()
    {
        try
        {
            await _backend.StopAsync().ConfigureAwait(false);
        }
        catch (BackendException e)
        {
            ServerLog.LogStopFailed(_log, _cfg.Name, e.Message);
        }
    }

    /// <summary>
    /// Runs the check every 2 s until it works or the timeout is used up.
    /// </summary>
    /// <param name="probe">The check that returns true once the awaited condition holds.</param>
    /// <param name="timeoutSeconds">The seconds to keep polling before giving up.</param>
    /// <returns>
    /// A task with true when the condition held in time; otherwise, false when it timed out.
    /// </returns>
    public async Task<bool> WaitForAsync(Func<Task<bool>> probe, int timeoutSeconds)
    {
        var deadline = _time.GetUtcNow() + TimeSpan.FromSeconds(timeoutSeconds);
        while (true)
        {
            if (await probe().ConfigureAwait(false))
            {
                return true;
            }

            if (_time.GetUtcNow() >= deadline)
            {
                return false;
            }

            await PauseAsync().ConfigureAwait(false);
        }
    }
}
