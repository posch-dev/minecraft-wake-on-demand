using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to stats with the load of the server.
/// </summary>
public sealed class StatsReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the CPU, RAM, disk and ticks-per-second figures.
    /// </summary>
    public ServerStats? Stats { get; set; }
}
