namespace McWod.Core.Config;

/// <summary>
/// Settings for where log output goes: stdout or a rotating file.
/// </summary>
public sealed class LogConfig
{
    /// <summary>
    /// Gets or sets log file, empty = stdout (journald under systemd).
    /// </summary>
    public string File { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the size in megabytes at which the log file is rotated. Defaults to 10.
    /// </summary>
    public int MaxSizeMb { get; set; } = 10;

    /// <summary>
    /// Gets or sets rotated files to keep (file.1 .. file.N).
    /// </summary>
    public int Keep { get; set; } = 3;

    /// <summary>
    /// Gets or sets lowest event level the McWOD log keeps: debug, info, warning, error.
    /// </summary>
    public string Level { get; set; } = "info";
}
