namespace McWod.Core.Config;

/// <summary>
/// One Minecraft server and everything about waking it.
/// </summary>
public sealed class ServerConfig
{
    /// <summary>
    /// Gets or sets the label that identifies this server in logs and the web interface.
    /// </summary>
    public string Name { get; set; } = "server";

    /// <summary>
    /// Gets or sets the MAC address of the server PC, the target of the wake-on-LAN packet.
    /// </summary>
    public string Mac { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the LAN IP address of the server PC.
    /// </summary>
    public string Ip { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the TCP port of the Minecraft server on the server PC. Defaults to 25565.
    /// </summary>
    public int McPort { get; set; } = 25565;

    /// <summary>
    /// Gets or sets the name of the Docker container that runs Minecraft. Defaults to minecraft.
    /// </summary>
    public string ContainerName { get; set; } = "minecraft";

    /// <summary>
    /// Gets or sets how to log in to the server PC over SSH.
    /// </summary>
    public SshConfig Ssh { get; set; } = new();

    /// <summary>
    /// Gets or sets how the wake-on-LAN packet is sent.
    /// </summary>
    public WolConfig Wol { get; set; } = new();

    /// <summary>
    /// Gets or sets boot timeouts, cooldown, backoff.
    /// </summary>
    public TimeoutsConfig Timeouts { get; set; } = new();

    /// <summary>
    /// Gets or sets the texts shown in the server list and on login kicks.
    /// </summary>
    public MotdConfig Motd { get; set; } = new();

    /// <summary>
    /// Gets or sets icon in the server list while not online.
    /// </summary>
    public LookConfig Look { get; set; } = new();

    /// <summary>
    /// Gets or sets power draw of the server PC in watts, 0 = unknown (no kWh in the charts).
    /// </summary>
    public int PowerWatts { get; set; }

    /// <summary>
    /// Gets or sets the automatic sleep settings used when the server is empty.
    /// </summary>
    public SleepConfig Sleep { get; set; } = new();

    /// <summary>
    /// Gets or sets free space warning on the server PC.
    /// </summary>
    public DiskConfig Disk { get; set; } = new();

    /// <summary>
    /// Gets or sets the windows in which the server is forced on or off regardless of players.
    /// </summary>
    public List<ScheduleConfig> Schedules { get; set; } = new();

    /// <summary>
    /// Gets or sets names allowed to wake, empty = everyone.
    /// </summary>
    public List<string> WakeList { get; set; } = new();

    /// <summary>
    /// Gets or sets names that never wake it, whatever the wake list says.
    /// </summary>
    public List<string> WakeBlacklist { get; set; } = new();
}
