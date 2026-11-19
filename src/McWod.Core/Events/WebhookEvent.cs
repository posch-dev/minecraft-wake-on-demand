namespace McWod.Core.Events;

/// <summary>
/// One thing worth a notification, only the parts the event needs are set.
/// </summary>
public sealed class WebhookEvent
{
    /// <summary>
    /// Reason of wake_denied_list: name is on the wake blacklist.
    /// </summary>
    public const string BlacklistReason = "blacklist";

    /// <summary>
    /// Reason of wake_denied_list: name is not on the wake list.
    /// </summary>
    public const string NotListedReason = "not on wake list";

    /// <summary>
    /// Gets the event name, for example server_online.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the time at which the event happened.
    /// </summary>
    public DateTimeOffset Time { get; init; }

    /// <summary>
    /// Gets the player name for join, leave and denied events.
    /// </summary>
    public string? Player { get; init; }

    /// <summary>
    /// Gets who woke or stopped the server, for example schedule when a timer did it.
    /// </summary>
    public string? Who { get; init; }

    /// <summary>
    /// Gets boot time, uptime, play time, idle minutes.
    /// </summary>
    public TimeSpan? Duration { get; init; }

    /// <summary>
    /// Gets the number of players online after the event.
    /// </summary>
    public int? Online { get; init; }

    /// <summary>
    /// Gets the player limit of the server. 0 or null means unknown.
    /// </summary>
    public int? Max { get; init; }

    /// <summary>
    /// Gets HH:mm of a schedule event (end or start).
    /// </summary>
    public string? Until { get; init; }

    /// <summary>
    /// Gets the time left until the next wake attempt.
    /// </summary>
    public TimeSpan? Retry { get; init; }

    /// <summary>
    /// Gets the reason of the event: the cause for wake_failed, dyndns_failed, backup_failed, change_failed, disk_low and wake_denied_list, and what was changed for change_done.
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>
    /// Gets the version named by started and update events.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets the installed version in update_available events.
    /// </summary>
    public string? CurrentVersion { get; init; }

    /// <summary>
    /// Gets the IP address of the client, or the new public IP in address change events.
    /// </summary>
    public string? Ip { get; init; }

    /// <summary>
    /// Gets the host name that was blocked.
    /// </summary>
    public string? Host { get; init; }
}
