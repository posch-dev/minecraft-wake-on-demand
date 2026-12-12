using System.Globalization;
using McWod.Core.Config;
using McWod.Core.Sleep;

namespace McWod.Power.Server;

/// <summary>
/// Finds the forced-off windows of the schedule and remembers a forced start made inside one.
/// </summary>
internal sealed class OffWindow
{
    private readonly ServerConfig _cfg;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private DateTime? _forcedStart; // end of the off window a forced start was made in

    /// <summary>
    /// Initializes a new instance of the <see cref="OffWindow"/> class. Starts with no forced start.
    /// </summary>
    /// <param name="cfg">The server config, whose schedules define the off windows.</param>
    /// <param name="time">The time source for timestamps and deadlines.</param>
    public OffWindow(ServerConfig cfg, TimeProvider time)
    {
        _cfg = cfg;
        _time = time;
    }

    /// <summary>
    /// Returns the end of the current off window as local HH:mm, or null when none is active.
    /// </summary>
    /// <returns>
    /// The end time as HH:mm, or null when there is none.
    /// </returns>
    public string? Until() => End()?.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>
    /// Makes the current off window leave this start alone.
    /// </summary>
    public void ForceStart()
    {
        lock (_lock)
        {
            _forcedStart = End();
        }
    }

    /// <summary>
    /// Returns whether a forced start in the current off window is active.
    /// </summary>
    /// <returns>
    /// True when the server is not stopped by the off window; otherwise, false.
    /// </returns>
    public bool ForcedStartRunning()
    {
        var end = End();
        lock (_lock)
        {
            return end is not null && end == _forcedStart;
        }
    }

    private DateTime? End() => ScheduleWindows.ActiveEnd(_cfg.Schedules, "off", _time.GetLocalNow().DateTime);
}
