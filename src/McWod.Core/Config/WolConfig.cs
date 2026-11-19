namespace McWod.Core.Config;

/// <summary>
/// Settings of the wake-on-LAN packet that powers on the server PC.
/// </summary>
public sealed class WolConfig
{
    /// <summary>
    /// Gets or sets how the packet is sent, broadcast or unicast. Defaults to broadcast.
    /// </summary>
    public string Mode { get; set; } = "broadcast";

    /// <summary>
    /// Gets or sets only for broadcast, empty = 255.255.255.255.
    /// </summary>
    public string BroadcastAddress { get; set; } = string.Empty;
}
