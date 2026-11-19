namespace McWod.Core.Config;

/// <summary>
/// Settings for putting the server to sleep automatically once nobody is online.
/// </summary>
public sealed class SleepConfig
{
    /// <summary>
    /// Gets or sets a value indicating whether on by default.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets stop = stop container, suspend = suspend PC (needs sudo there).
    /// </summary>
    public string Mode { get; set; } = "stop";

    /// <summary>
    /// Gets or sets how many minutes the server may stay empty before it is put to sleep. Defaults to 10.
    /// </summary>
    public int IdleMinutes { get; set; } = 10;

    /// <summary>
    /// Gets or sets a value indicating whether suspend mode: wait for the backup after the stop before suspending the PC.
    /// </summary>
    public bool WaitForBackup { get; set; } = true;
}
