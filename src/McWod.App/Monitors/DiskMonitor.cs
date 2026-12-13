using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Dashboard;
using McWod.Power.Server;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging;

namespace McWod.App.Monitors;

/// <summary>
/// Watches the free space on the server PC while the server runs and raises disk_low once per crossing of the limit.
/// </summary>
public sealed partial class DiskMonitor
{
    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(15);

    private readonly ServerAdmin _admin;
    private readonly ServerInstance _server;
    private readonly DiskConfig _config;
    private readonly TimeProvider _time;
    private readonly ILogger<DiskMonitor> _log;

    /// <summary>
    /// Initializes a new instance of the <see cref="DiskMonitor"/> class. It needs the server admin, the server instance and the disk limits.
    /// </summary>
    /// <param name="admin">The server admin that reads the stats and holds the state.</param>
    /// <param name="server">The server instance; the monitor only looks while it is online, because the PC is up then.</param>
    /// <param name="config">The disk limits.</param>
    /// <param name="time">The clock, replaced by a fake in tests.</param>
    /// <param name="log">The logger for this class.</param>
    public DiskMonitor(ServerAdmin admin, ServerInstance server, DiskConfig config, TimeProvider time, ILogger<DiskMonitor> log)
    {
        _admin = admin;
        _server = server;
        _config = config;
        _time = time;
        _log = log;
    }

    /// <summary>
    /// Checks the free space every 15 minutes until cancelled.
    /// </summary>
    /// <param name="ct">The token that cancels the loop.</param>
    /// <returns>
    /// A task that completes when the token is cancelled.
    /// </returns>
    public Task RunAsync(CancellationToken ct) => BackgroundTask.EveryAsync(Tick, _time, () => PollAsync(ct), ct);

    /// <summary>
    /// Looks once at the free space on the server PC.
    /// </summary>
    /// <param name="ct">The token that cancels the poll.</param>
    /// <returns>
    /// A task that completes when the poll is done.
    /// </returns>
    internal async Task PollAsync(CancellationToken ct)
    {
        if (_server.State != ServerState.Online)
        {
            return;
        }

        ServerStats s;
        try
        {
            s = await _admin.StatsAsync(false, ct).ConfigureAwait(false);
        }
        catch (BackendException e)
        {
            LogReadFailed(_log, e.Message);
            return;
        }

        _admin.SetDiskProblem(DiskLimits.Low(s, _config), _time.GetUtcNow());
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Disk look failed: {Reason}")]
    private static partial void LogReadFailed(ILogger logger, string reason);
}
