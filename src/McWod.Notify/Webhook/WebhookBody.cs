using System.Text.Json.Serialization;

namespace McWod.Notify.Webhook;

/// <summary>
/// Gets the the json format body, property order is the wire order, null = left out.
/// </summary>
internal sealed record WebhookBody
{
    /// <summary>
    /// Gets the event name such as server_online or player_join, always present.
    /// </summary>
    [JsonPropertyName("event")]
    public required string Event { get; init; }

    /// <summary>
    /// Gets the uTC time of the event as ISO 8601, always present.
    /// </summary>
    [JsonPropertyName("time")]
    public required string Time { get; init; }

    /// <summary>
    /// Gets the player name for player events, null for other events.
    /// </summary>
    [JsonPropertyName("player")]
    public string? Player { get; init; }

    /// <summary>
    /// Gets the host name the event is about (for example the rejected hostname), null when not applicable.
    /// </summary>
    [JsonPropertyName("host")]
    public string? Host { get; init; }

    /// <summary>
    /// Gets the who or what started the server, null when unknown, not enabled or for server_stopped.
    /// </summary>
    [JsonPropertyName("woken_by")]
    public string? WokenBy { get; init; }

    /// <summary>
    /// Gets the who or what stopped the server, only set for server_stopped, null otherwise.
    /// </summary>
    [JsonPropertyName("stopped_by")]
    public string? StoppedBy { get; init; }

    /// <summary>
    /// Gets the seconds the server needed to come online, only for server_online and wake_failed, null otherwise.
    /// </summary>
    [JsonPropertyName("boot_seconds")]
    public long? BootSeconds { get; init; }

    /// <summary>
    /// Gets the seconds the player was online, only for player_leave, null otherwise.
    /// </summary>
    [JsonPropertyName("play_seconds")]
    public long? PlaySeconds { get; init; }

    /// <summary>
    /// Gets the seconds until the server goes to sleep, only for sleep_soon, null otherwise.
    /// </summary>
    [JsonPropertyName("sleep_in_seconds")]
    public long? SleepInSeconds { get; init; }

    /// <summary>
    /// Gets the seconds the server has been up for events other than boot, play and sleep timers, null when the duration field is off.
    /// </summary>
    [JsonPropertyName("uptime_seconds")]
    public long? UptimeSeconds { get; init; }

    /// <summary>
    /// Gets the number of players online, null when the players field is off or unknown.
    /// </summary>
    [JsonPropertyName("players_online")]
    public int? PlayersOnline { get; init; }

    /// <summary>
    /// Gets the player slot limit, null unless players_online is set and the limit is known.
    /// </summary>
    [JsonPropertyName("players_max")]
    public int? PlayersMax { get; init; }

    /// <summary>
    /// Gets the time until which the server is blocked or scheduled (for example the downtime end), null when the time field is off.
    /// </summary>
    [JsonPropertyName("until")]
    public string? Until { get; init; }

    /// <summary>
    /// Gets the seconds after which a wake can be retried, rounded up, null when the retry field is off.
    /// </summary>
    [JsonPropertyName("retry_seconds")]
    public long? RetrySeconds { get; init; }

    /// <summary>
    /// Gets the short reason text (for example why a wake failed), null when the reason field is off.
    /// </summary>
    [JsonPropertyName("reason")]
    public string? Reason { get; init; }

    /// <summary>
    /// Gets the server version involved in an update event, null when the version field is off.
    /// </summary>
    [JsonPropertyName("version")]
    public string? Version { get; init; }

    /// <summary>
    /// Gets the version currently installed, null when the version field is off.
    /// </summary>
    [JsonPropertyName("current_version")]
    public string? CurrentVersion { get; init; }

    /// <summary>
    /// Gets the client IP address that caused the event, null when the ip field is off.
    /// </summary>
    [JsonPropertyName("ip")]
    public string? Ip { get; init; }

    /// <summary>
    /// Gets the human-readable message text, always present.
    /// </summary>
    [JsonPropertyName("message")]
    public required string Message { get; init; }
}
