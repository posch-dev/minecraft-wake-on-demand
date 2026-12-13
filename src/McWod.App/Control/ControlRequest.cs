namespace McWod.App.Control;

/// <summary>
/// Represents one request line sent over the control socket, for example {"cmd":"status"}.
/// </summary>
public sealed class ControlRequest
{
    /// <summary>
    /// Gets or sets the command name, such as status, wake, stop, restart, restart-mcwod, sleep, subscribe, console, stats, worlds, props, icon, history, events, rcon or a wrapper change.
    /// </summary>
    public string? Cmd { get; set; }

    /// <summary>
    /// Gets or sets the command arguments, for example ["add", "Gronkh"] for whitelist.
    /// </summary>
    public string[]? Args { get; set; }
}
