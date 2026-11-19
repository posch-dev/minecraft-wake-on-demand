namespace McWod.Core.Config;

/// <summary>
/// One forced on or off window of a server, given by weekdays and a start and end time. It may cross midnight.
/// </summary>
public sealed class ScheduleConfig
{
    /// <summary>
    /// Gets or sets on = forced on, off = forced off.
    /// </summary>
    public string Mode { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the weekdays the window applies to, as mon to sun. Empty means every day.
    /// </summary>
    public List<string> Days { get; set; } = new();

    /// <summary>
    /// Gets or sets the start of the window as HH:mm local time.
    /// </summary>
    public string From { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the end of the window as HH:mm local time.
    /// </summary>
    public string To { get; set; } = string.Empty;
}
