namespace McWod.App.Control;

/// <summary>
/// Represents the state of McWOD and the server, as the reply to status, wake, stop and the first line of subscribe.
/// </summary>
public sealed class StatusReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the state name in lowercase.
    /// </summary>
    public string? State { get; set; }

    /// <summary>
    /// Gets or sets the server name from the config.
    /// </summary>
    public string? Server { get; set; }

    /// <summary>
    /// Gets or sets the Minecraft version name, if it was ever seen.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    /// Gets or sets the names of the online players.
    /// </summary>
    public string[]? Players { get; set; }

    /// <summary>
    /// Gets or sets the number of boot failures in a row.
    /// </summary>
    public int? Failures { get; set; }

    /// <summary>
    /// Gets or sets the seconds before the next wake is allowed again. Null means no cooldown runs.
    /// </summary>
    public int? CooldownSeconds { get; set; }

    /// <summary>
    /// Gets or sets the time until which joins do not wake the server. Null means wake is not suspended.
    /// </summary>
    public DateTimeOffset? WakeSuspendedUntil { get; set; }

    /// <summary>
    /// Gets or sets when the forced-off window ends (HH:mm, local). Null means none is running.
    /// </summary>
    public string? ForcedOffUntil { get; set; }

    /// <summary>
    /// Gets or sets the last backup trouble (failed, stale, broken archive). Null means none.
    /// </summary>
    public string? BackupProblem { get; set; }

    /// <summary>
    /// Gets or sets the background change that runs now (version, type, world delete). Null means none.
    /// </summary>
    public string? Busy { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the server PC does not answer (suspended or off). It is only set after "status pc". Null means it answers or nobody asked.
    /// </summary>
    public bool? PcAsleep { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a backup runs now (manual or before sleep). Null means none.
    /// </summary>
    public bool? BackupRunning { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the server has no world yet and so cannot start. Null means it has one or this is not known.
    /// </summary>
    public bool? NoWorld { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a world restore runs now, so the server cannot start. Null means none.
    /// </summary>
    public bool? Restoring { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether McWOD is being uninstalled, in which case restoring is set too. Null means no.
    /// </summary>
    public bool? Uninstalling { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a supervisor (systemd, container) starts McWOD again after restart-mcwod. Null means none.
    /// </summary>
    public bool? CanRestartMcwod { get; set; }

    /// <summary>
    /// Gets or sets how the last background change ended. Null means none yet.
    /// </summary>
    public string? ChangeResult { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the last background change failed. Null means none yet.
    /// </summary>
    public bool? ChangeFailed { get; set; }

    /// <summary>
    /// Gets or sets the steps of the last change that went through. Null means none.
    /// </summary>
    public string[]? ChangeDone { get; set; }

    /// <summary>
    /// Gets or sets when the last background change ended.
    /// </summary>
    public DateTimeOffset? ChangeAt { get; set; }

    /// <summary>
    /// Gets or sets the disk problem on the server PC when it is under its limit (which disk, how much free). Null means fine.
    /// </summary>
    public string? DiskProblem { get; set; }

    /// <summary>
    /// Gets or sets the version of this McWOD.
    /// </summary>
    public string? McwodVersion { get; set; }

    /// <summary>
    /// Gets or sets the newer McWOD release. Null means up to date or not looked yet.
    /// </summary>
    public string? UpdateVersion { get; set; }

    /// <summary>
    /// Gets or sets the page with the changes of that release.
    /// </summary>
    public string? UpdateUrl { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether that release is a new major version, which starts by button only. Null means no.
    /// </summary>
    public bool? UpdateMajor { get; set; }

    /// <summary>
    /// Gets or sets what to do by hand because no helper is there. Null means the helper does it.
    /// </summary>
    public string? UpdateManual { get; set; }

    /// <summary>
    /// Gets or sets how the last update ended. Null means none yet.
    /// </summary>
    public string? UpdateResult { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the last update was refused or rolled back. Null means no.
    /// </summary>
    public bool? UpdateFailed { get; set; }

    /// <summary>
    /// Gets or sets the problem when the wrapper on the server PC could not be renewed or kept the compose file. Null means fine.
    /// </summary>
    public string? WrapperProblem { get; set; }
}
